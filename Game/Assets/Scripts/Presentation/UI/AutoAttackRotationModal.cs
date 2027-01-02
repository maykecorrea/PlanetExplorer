using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal AAA de configuracao da rotacao ordenada de habilidades do Ataque Automatico.
    /// Aberto pelo clique esquerdo no medalhao da Espada Cosmica. Segue a arquitetura uGUI
    /// de <see cref="SkillHotbarPickerModal"/> com Canvas dedicado (<c>sortingOrder = 220</c>),
    /// sprites procedurais (<see cref="PdProceduralUiSprites"/>), icones PNG reais e bloqueio
    /// duplo de input (<see cref="PartyUiInputGate"/> + <see cref="UIInputBlocker"/>).
    /// Zero emojis ou glifos-icone Unicode em textos de UI.
    /// </summary>
    public sealed class AutoAttackRotationModal : MonoBehaviour
    {
        public const string GateOwner = "auto-attack-rotation-modal";
        public const int ModalSortingOrder = 220;

        public const string SwordIconResource = "Textures/UI/Hud/icon_auto_attack_sword_aaa";
        public const string CloseIconResource = "Textures/UI/Tutorial/btn_tut_close_x_aaa";
        public const string MoveUpIconResource = "Textures/UI/Items/icon_equip_compare_up";
        public const string MoveDownIconResource = "Textures/UI/Items/icon_equip_compare_down";
        public const string CheckOkIconResource = "Textures/UI/Tutorial/icon_tut_check_ok";

        private const float OpenSeconds = 0.14f;
        private const float FramePad = 28f;
        private const float HeaderH = 104f;
        private const float ActionBarH = 60f;
        private const float FooterH = 82f;
        private const float RowHeight = 68f;

        private static readonly Color Gold = new Color(0.965f, 0.886f, 0.627f, 1f);
        private static readonly Color GoldHi = new Color(1.000f, 0.840f, 0.420f, 1f);
        private static readonly Color Cyan = new Color(0.450f, 0.860f, 1.000f, 1f);
        private static readonly Color Emerald = new Color(0.430f, 0.910f, 0.720f, 1f);
        private static readonly Color SlateText = new Color(0.720f, 0.810f, 0.940f, 1f);
        private static readonly Color DangerBorder = new Color(0.950f, 0.430f, 0.430f, 0.88f);
        private static readonly Color DangerBg = new Color(0.300f, 0.080f, 0.110f, 0.96f);
        private static readonly Color DangerText = new Color(1.000f, 0.740f, 0.700f, 1f);

        private static AutoAttackRotationModal _current;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        public static bool IsOpen => _current != null;

        private GameSession _session;
        private CombatUnitState _unit;
        private AutoAttackSkillRotationConfig _config;
        private Font _latinFont;
        private Font _activeFont;
        private Action _onChanged;

        private CanvasGroup _group;
        private RectTransform _card;
        private RectTransform _scrollContent;
        private ScrollRect _scrollRect;
        private Vector2 _lastRootSize;

        private Text _titleText;
        private Text _subtitleText;
        private Text _powerBtnText;
        private Image _powerBtnFill;
        private Image _powerBtnBorder;
        private Text _enableAllBtnText;
        private Text _basicOnlyBtnText;
        private Text _footerHintText;
        private Text _primaryBtnText;
        private Image _primaryBtnFill;
        private Image _primaryBtnBorder;

        private GameObject _tooltipGo;
        private RectTransform _tooltipRect;
        private Text _tooltipText;

        private Texture2D _swordTex;
        private Texture2D _closeTex;
        private Texture2D _moveUpTex;
        private Texture2D _moveDownTex;
        private Texture2D _checkOkTex;

        private float _t;
        private bool _closing;
        private bool _built;
        private bool _gateHeld;
        private GameLanguage _renderedLanguage = (GameLanguage)(-1);

        public static AutoAttackRotationModal Open(
            Transform canvasRoot,
            Font font,
            GameSession session,
            CombatUnitState unit = null,
            Action onChanged = null)
        {
            if (canvasRoot == null || session == null)
                return null;

            CombatUnitState resolvedUnit = unit
                ?? (session.PlayerSquad != null && session.PlayerSquad.Count > 0 ? session.PlayerSquad[0] : null);
            if (resolvedUnit == null)
                return null;

            if (_current != null)
                _current.CloseImmediate();

            var go = new GameObject(
                "AutoAttackRotationModal",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(AutoAttackRotationModal));
            go.transform.SetParent(canvasRoot, false);
            go.transform.SetAsLastSibling();

            var dedicatedCanvas = go.GetComponent<Canvas>();
            dedicatedCanvas.overrideSorting = true;
            dedicatedCanvas.sortingOrder = ModalSortingOrder;

            var modal = go.GetComponent<AutoAttackRotationModal>();
            modal._session = session;
            modal._unit = resolvedUnit;
            modal._config = AutoAttackSkillRotationState.GetFor(session, resolvedUnit).Clone();
            modal._latinFont = font ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            modal._onChanged = onChanged;
            modal._group = go.GetComponent<CanvasGroup>();

            _current = modal;
            modal._gateHeld = true;
            PartyUiInputGate.Set(GateOwner, true);
            UIInputBlocker.SetSoftMenuOpen(GateOwner, true);

            GameSettingsManager.EnsureLoaded();
            modal.LoadIcons();
            modal.Build();
            modal._built = true;
            return modal;
        }

        public static void CloseCurrent()
        {
            if (_current != null)
                _current.Close();
        }

        private void OnEnable()
        {
            AutoAttackToggleState.Changed -= HandleAutoAttackChanged;
            AutoAttackToggleState.Changed += HandleAutoAttackChanged;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
        }

        private void OnDisable()
        {
            AutoAttackToggleState.Changed -= HandleAutoAttackChanged;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            HideTooltip();
        }

        private void HandleAutoAttackChanged(bool _)
        {
            if (!_built || _closing)
                return;
            RefreshHeaderAndControls();
        }

        private void HandleSettingsChanged()
        {
            if (!_built || _closing)
                return;
            if (GameSettingsManager.CurrentLanguage != _renderedLanguage)
            {
                RefreshHeaderAndControls();
                RebuildScrollRows();
            }
        }

        private void LoadIcons()
        {
            _swordTex = Resources.Load<Texture2D>(SwordIconResource);
            _closeTex = Resources.Load<Texture2D>(CloseIconResource);
            _moveUpTex = Resources.Load<Texture2D>(MoveUpIconResource);
            _moveDownTex = Resources.Load<Texture2D>(MoveDownIconResource);
            _checkOkTex = Resources.Load<Texture2D>(CheckOkIconResource);
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            Fill(rt);

            var scrim = GetComponent<Image>();
            scrim.color = new Color(0.008f, 0.014f, 0.036f, 0.78f);
            scrim.raycastTarget = true;
            _group.alpha = 0f;

            var scrimBtn = gameObject.AddComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.targetGraphic = scrim;
            scrimBtn.onClick.AddListener(Close);

            // Card principal com moldura ornamental e absorcao de clique
            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(transform, false);
            _card = (RectTransform)cardGo.transform;
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);

            var cardHit = cardGo.GetComponent<Image>();
            cardHit.color = new Color(0f, 0f, 0f, 0.001f);
            cardHit.raycastTarget = true;
            var cardAbsorb = cardGo.GetComponent<Button>();
            cardAbsorb.transition = Selectable.Transition.None;
            cardAbsorb.targetGraphic = cardHit;

            Stretch(NewImage(_card, "Halo", PdProceduralUiSprites.SoftGlow, new Color(0.24f, 0.58f, 1f, 0.30f)), -14f).raycastTarget = false;
            Stretch(NewImage(_card, "Frame", PdProceduralUiSprites.OrnateFrame, Color.white), 0f).raycastTarget = false;
            var sheen = NewImage(_card, "Sheen", PdProceduralUiSprites.TopSheen, new Color(0.35f, 0.62f, 1f, 0.12f));
            sheen.raycastTarget = false;
            var srt = sheen.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.45f);
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(14f, 0f);
            srt.offsetMax = new Vector2(-14f, -14f);

            _activeFont = ResolveFontForLanguage(GameSettingsManager.CurrentLanguage);

            BuildHeader(_card);
            BuildActionBar(_card);
            BuildScrollList(_card);
            BuildFooter(_card);
            BuildTooltip(_card);

            Relayout(true);
            RefreshHeaderAndControls();
            RebuildScrollRows();
        }

        private void BuildHeader(RectTransform card)
        {
            // Emblema com icone PNG real da espada cosmica
            var emblem = NewImage(card, "HeaderEmblem", PdProceduralUiSprites.PlateFill, new Color(0.06f, 0.12f, 0.24f, 0.98f));
            emblem.raycastTarget = false;
            var ert = emblem.rectTransform;
            ert.anchorMin = ert.anchorMax = new Vector2(0f, 1f);
            ert.pivot = new Vector2(0f, 1f);
            ert.anchoredPosition = new Vector2(FramePad, -22f);
            ert.sizeDelta = new Vector2(56f, 56f);
            Stretch(NewImage(ert, "Border", PdProceduralUiSprites.PlateBorderSprite, GoldHi), 0f).raycastTarget = false;
            AddRawIcon(ert, "SwordIcon", _swordTex, 5f);

            _titleText = Label(card, string.Empty, 23, FontStyle.Bold, GoldHi, TextAnchor.MiddleLeft);
            _titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var trt = (RectTransform)_titleText.transform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(FramePad + 70f, -22f);
            trt.sizeDelta = new Vector2(-(FramePad * 2f + 132f), 30f);

            _subtitleText = Label(card, string.Empty, 13, FontStyle.Normal, SlateText, TextAnchor.UpperLeft);
            _subtitleText.verticalOverflow = VerticalWrapMode.Truncate;
            var subRt = (RectTransform)_subtitleText.transform;
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0f, 1f);
            subRt.anchoredPosition = new Vector2(FramePad + 70f, -54f);
            subRt.sizeDelta = new Vector2(-(FramePad * 2f + 132f), 22f);

            // Botao fechar com PNG real (btn_tut_close_x_aaa)
            var closeGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(SkillPickerCellHover));
            closeGo.transform.SetParent(card, false);
            var crt = (RectTransform)closeGo.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-FramePad, -26f);
            crt.sizeDelta = new Vector2(44f, 44f);
            var closeHit = closeGo.GetComponent<Image>();
            closeHit.color = new Color(0f, 0f, 0f, 0.001f);
            var closeBtn = closeGo.GetComponent<Button>();
            closeBtn.transition = Selectable.Transition.None;
            closeBtn.targetGraphic = closeHit;
            closeBtn.onClick.AddListener(Close);

            var closeGlow = Stretch(NewImage(crt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(GoldHi.r, GoldHi.g, GoldHi.b, 0f)), -6f);
            closeGlow.raycastTarget = false;
            var closeFill = Stretch(NewImage(crt, "Fill", PdProceduralUiSprites.PlateFill, new Color(0.08f, 0.13f, 0.24f, 0.96f)), 0f);
            closeFill.raycastTarget = false;
            var closeBorder = Stretch(NewImage(crt, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(0.90f, 0.74f, 0.34f, 0.78f)), 0f);
            closeBorder.raycastTarget = false;
            AddRawIcon(crt, "CloseIcon", _closeTex, 9f);

            AttachHover(closeGo, closeGlow, closeBorder, closeFill, crt, GoldHi, isButton: true);

            // Divisor dourado
            var line = NewImage(card, "HeaderDivider", PdProceduralUiSprites.FadeLine, new Color(0.90f, 0.74f, 0.32f, 0.92f));
            line.raycastTarget = false;
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -(HeaderH - 12f));
            lrt.sizeDelta = new Vector2(-(FramePad * 2f), 4f);

            var dia = NewImage(card, "DividerGem", PdProceduralUiSprites.PlateFill, Cyan);
            dia.raycastTarget = false;
            dia.pixelsPerUnitMultiplier = 4f;
            var drt = dia.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 1f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(0f, -(HeaderH - 10f));
            drt.sizeDelta = new Vector2(10f, 10f);
            drt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private void BuildActionBar(RectTransform card)
        {
            var barGo = new GameObject("ActionBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(card, false);
            var barRt = (RectTransform)barGo.transform;
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -HeaderH);
            barRt.sizeDelta = new Vector2(-(FramePad * 2f), ActionBarH - 8f);

            var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var powerBtn = CreateStyledButton(
                barRt,
                "PowerToggleButton",
                string.Empty,
                new Color(0.08f, 0.11f, 0.18f, 0.98f),
                GoldHi,
                GoldHi,
                220f,
                42f,
                out _powerBtnText,
                out _powerBtnFill,
                out _powerBtnBorder);
            powerBtn.onClick.AddListener(OnClickPowerToggle);
            var pLe = powerBtn.gameObject.AddComponent<LayoutElement>();
            pLe.preferredWidth = 220f;
            pLe.preferredHeight = 42f;
            pLe.flexibleWidth = 1f;

            var enableAllBtn = CreateStyledButton(
                barRt,
                "EnableAllButton",
                string.Empty,
                new Color(0.07f, 0.21f, 0.34f, 0.98f),
                Cyan,
                new Color(0.84f, 0.95f, 1f, 1f),
                172f,
                42f,
                out _enableAllBtnText,
                out _,
                out _);
            enableAllBtn.onClick.AddListener(OnClickEnableAll);
            var eaLe = enableAllBtn.gameObject.AddComponent<LayoutElement>();
            eaLe.preferredWidth = 176f;
            eaLe.preferredHeight = 42f;

            var basicOnlyBtn = CreateStyledButton(
                barRt,
                "BasicOnlyButton",
                string.Empty,
                new Color(0.18f, 0.12f, 0.18f, 0.98f),
                new Color(0.82f, 0.56f, 0.36f, 0.88f),
                Gold,
                162f,
                42f,
                out _basicOnlyBtnText,
                out _,
                out _);
            basicOnlyBtn.onClick.AddListener(OnClickBasicOnly);
            var boLe = basicOnlyBtn.gameObject.AddComponent<LayoutElement>();
            boLe.preferredWidth = 166f;
            boLe.preferredHeight = 42f;
        }

        private void BuildScrollList(RectTransform card)
        {
            float topOffset = HeaderH + ActionBarH;

            var viewGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewGo.transform.SetParent(card, false);
            var viewRt = (RectTransform)viewGo.transform;
            viewRt.anchorMin = Vector2.zero;
            viewRt.anchorMax = Vector2.one;
            viewRt.offsetMin = new Vector2(FramePad, FooterH);
            viewRt.offsetMax = new Vector2(-(FramePad + 16f), -topOffset);
            viewGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewGo.transform, false);
            _scrollContent = (RectTransform)contentGo.transform;
            _scrollContent.anchorMin = new Vector2(0f, 1f);
            _scrollContent.anchorMax = new Vector2(1f, 1f);
            _scrollContent.pivot = new Vector2(0.5f, 1f);
            _scrollContent.anchoredPosition = Vector2.zero;
            _scrollContent.sizeDelta = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(2, 6, 4, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childAlignment = TextAnchor.UpperLeft;

            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Barra de rolagem estilizada
            var sbGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(card, false);
            var sbRt = (RectTransform)sbGo.transform;
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-FramePad - 10f, FooterH + 6f);
            sbRt.offsetMax = new Vector2(-FramePad, -topOffset - 4f);
            var track = sbGo.GetComponent<Image>();
            track.sprite = PdProceduralUiSprites.PlateFill;
            track.type = Image.Type.Sliced;
            track.color = new Color(0.02f, 0.05f, 0.11f, 0.90f);
            track.pixelsPerUnitMultiplier = 4f;

            var area = new GameObject("Area", typeof(RectTransform));
            area.transform.SetParent(sbGo.transform, false);
            Fill((RectTransform)area.transform);
            var handle = NewImage((RectTransform)area.transform, "Handle", PdProceduralUiSprites.PlateFill, new Color(0.86f, 0.70f, 0.30f, 0.90f));
            handle.pixelsPerUnitMultiplier = 4f;
            Fill(handle.rectTransform);

            var sb = sbGo.GetComponent<Scrollbar>();
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            sb.direction = Scrollbar.Direction.BottomToTop;

            _scrollRect = viewGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = viewRt;
            _scrollRect.content = _scrollContent;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 34f;
            _scrollRect.verticalScrollbar = sb;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void BuildFooter(RectTransform card)
        {
            var line = NewImage(card, "FooterDivider", PdProceduralUiSprites.FadeLine, new Color(0.90f, 0.74f, 0.32f, 0.75f));
            line.raycastTarget = false;
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.anchoredPosition = new Vector2(0f, FooterH - 4f);
            lrt.sizeDelta = new Vector2(-(FramePad * 2f), 3f);

            var footerGo = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            footerGo.transform.SetParent(card, false);
            var frt = (RectTransform)footerGo.transform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 18f);
            frt.sizeDelta = new Vector2(-(FramePad * 2f), 50f);

            var hlg = footerGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _footerHintText = Label(frt, string.Empty, 12, FontStyle.Normal, SlateText, TextAnchor.MiddleLeft);
            _footerHintText.verticalOverflow = VerticalWrapMode.Truncate;
            var hintLe = _footerHintText.gameObject.AddComponent<LayoutElement>();
            hintLe.flexibleWidth = 1f;
            hintLe.preferredHeight = 46f;

            var primaryBtn = CreateStyledButton(
                frt,
                "PrimaryFooterButton",
                string.Empty,
                new Color(0.08f, 0.30f, 0.22f, 0.98f),
                Emerald,
                GoldHi,
                238f,
                46f,
                out _primaryBtnText,
                out _primaryBtnFill,
                out _primaryBtnBorder);
            primaryBtn.onClick.AddListener(OnClickPrimaryFooter);
            var priLe = primaryBtn.gameObject.AddComponent<LayoutElement>();
            priLe.preferredWidth = 238f;
            priLe.preferredHeight = 46f;
        }

        private void BuildTooltip(RectTransform card)
        {
            var bg = NewImage(card, "HoverTooltip", PdProceduralUiSprites.PlateFill, new Color(0.03f, 0.06f, 0.14f, 0.97f));
            bg.raycastTarget = false;
            bg.pixelsPerUnitMultiplier = 3f;
            _tooltipGo = bg.gameObject;
            _tooltipRect = bg.rectTransform;
            _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRect.pivot = new Vector2(0.5f, 0f);
            _tooltipRect.sizeDelta = new Vector2(220f, 28f);

            Stretch(NewImage(_tooltipRect, "Border", PdProceduralUiSprites.PlateBorderSprite, GoldHi), 0f).raycastTarget = false;
            _tooltipText = Label(_tooltipRect, string.Empty, 11, FontStyle.Bold, Cyan, TextAnchor.MiddleCenter);
            _tooltipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Fill((RectTransform)_tooltipText.transform, 4f);
            _tooltipGo.SetActive(false);
        }

        private void ShowTooltip(RectTransform anchor, string text)
        {
            if (_tooltipGo == null || _tooltipText == null || _card == null || anchor == null || string.IsNullOrEmpty(text))
                return;

            _tooltipText.font = _activeFont;
            _tooltipText.text = text;
            float w = Mathf.Clamp(_tooltipText.preferredWidth + 24f, 120f, 340f);
            _tooltipRect.sizeDelta = new Vector2(w, 28f);

            Vector3 worldTop = anchor.TransformPoint(new Vector3(0f, anchor.rect.height * 0.5f + 6f, 0f));
            Vector2 localPos = _card.InverseTransformPoint(worldTop);
            _tooltipRect.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            _tooltipGo.transform.SetAsLastSibling();
            _tooltipGo.SetActive(true);
        }

        private void HideTooltip()
        {
            if (_tooltipGo != null)
                _tooltipGo.SetActive(false);
        }

        private void RefreshHeaderAndControls()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            _renderedLanguage = lang;
            _activeFont = ResolveFontForLanguage(lang);

            bool isAutoOn = AutoAttackToggleState.Enabled;
            string unitName = _unit != null && !string.IsNullOrWhiteSpace(_unit.Name)
                ? _unit.Name
                : (_unit != null && !string.IsNullOrWhiteSpace(_unit.UnitId) ? _unit.UnitId : "Hero");

            if (_titleText != null)
            {
                _titleText.font = _activeFont;
                _titleText.text = AutoAttackLocalizationCatalog.GetModalTitle(lang);
            }
            if (_subtitleText != null)
            {
                _subtitleText.font = _activeFont;
                _subtitleText.text = unitName + " - " + AutoAttackLocalizationCatalog.GetModalSubtitle(lang, _config.Count);
            }

            // Botao de energia ao vivo: mostra acao de desligar quando ON (esmeralda/dourado) e ligar quando OFF (obsidiana-dourado)
            if (_powerBtnText != null)
            {
                _powerBtnText.font = _activeFont;
                _powerBtnText.text = isAutoOn
                    ? AutoAttackLocalizationCatalog.GetModalPowerOffLabel(lang)
                    : AutoAttackLocalizationCatalog.GetModalPowerOnLabel(lang);
                _powerBtnText.color = isAutoOn ? GoldHi : Gold;
            }
            if (_powerBtnFill != null)
            {
                _powerBtnFill.color = isAutoOn
                    ? new Color(0.06f, 0.30f, 0.22f, 0.98f)
                    : new Color(0.08f, 0.09f, 0.14f, 0.98f);
            }
            if (_powerBtnBorder != null)
            {
                _powerBtnBorder.color = isAutoOn
                    ? Color.Lerp(Emerald, GoldHi, 0.38f)
                    : new Color(0.86f, 0.70f, 0.32f, 0.85f);
            }

            if (_enableAllBtnText != null)
            {
                _enableAllBtnText.font = _activeFont;
                _enableAllBtnText.text = AutoAttackLocalizationCatalog.GetModalEnableAllLabel(lang);
            }
            if (_basicOnlyBtnText != null)
            {
                _basicOnlyBtnText.font = _activeFont;
                _basicOnlyBtnText.text = AutoAttackLocalizationCatalog.GetModalBasicOnlyLabel(lang);
            }
            if (_footerHintText != null)
            {
                _footerHintText.font = _activeFont;
                _footerHintText.text = AutoAttackLocalizationCatalog.GetModalFooterHint(lang);
            }

            if (_primaryBtnText != null)
            {
                _primaryBtnText.font = _activeFont;
                _primaryBtnText.text = isAutoOn
                    ? AutoAttackLocalizationCatalog.GetModalCloseLabel(lang)
                    : AutoAttackLocalizationCatalog.GetModalConfirmAndStartLabel(lang);
                _primaryBtnText.color = isAutoOn ? Gold : new Color(0.95f, 1f, 0.96f, 1f);
            }
            if (_primaryBtnFill != null)
            {
                _primaryBtnFill.color = isAutoOn
                    ? new Color(0.07f, 0.19f, 0.36f, 0.98f)
                    : new Color(0.07f, 0.34f, 0.24f, 0.98f);
            }
            if (_primaryBtnBorder != null)
            {
                _primaryBtnBorder.color = isAutoOn ? new Color(0.90f, 0.74f, 0.32f, 0.92f) : Emerald;
            }
        }

        private List<ClassSkillBarSlotData> GetBarSlots()
        {
            if (_session == null || _unit == null)
                return new List<ClassSkillBarSlotData>();
            return _session.GetActiveHeroSkillBarSlots(_unit) ?? new List<ClassSkillBarSlotData>();
        }

        private static bool IsEligibleRotationSlot(ClassSkillBarSlotData slot)
        {
            return slot != null
                && slot.HasSkill
                && slot.IsUnlocked
                && !string.IsNullOrWhiteSpace(slot.SkillId)
                && !ClassSkillBarAndCooldownSystem.IsTacticalOnly(slot);
        }

        private void RebuildScrollRows()
        {
            if (_scrollContent == null)
                return;

            HideTooltip();
            for (int i = _scrollContent.childCount - 1; i >= 0; i--)
            {
                Transform child = _scrollContent.GetChild(i);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }

            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            List<ClassSkillBarSlotData> barSlots = GetBarSlots();

            var slotById = new Dictionary<string, ClassSkillBarSlotData>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < barSlots.Count; i++)
            {
                ClassSkillBarSlotData s = barSlots[i];
                if (IsEligibleRotationSlot(s) && !slotById.ContainsKey(s.SkillId.Trim()))
                    slotById[s.SkillId.Trim()] = s;
            }

            // Secao 1: Ordem de rotacao ativa
            BuildSectionHeader(_scrollContent, AutoAttackLocalizationCatalog.GetModalActiveSectionTitle(lang), GoldHi, _config.Count);

            if (_config.OrderedSkillIds.Count == 0)
            {
                BuildEmptyHintCard(_scrollContent, AutoAttackLocalizationCatalog.GetModalEmptyActiveHint(lang));
            }
            else
            {
                int total = _config.OrderedSkillIds.Count;
                for (int i = 0; i < total; i++)
                {
                    string skillId = _config.OrderedSkillIds[i];
                    slotById.TryGetValue(skillId.Trim(), out ClassSkillBarSlotData slot);
                    BuildActiveRotationRow(_scrollContent, i, total, skillId, slot, lang);
                }
            }

            // Espacamento entre secoes
            var spacer = new GameObject("SectionSpacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(_scrollContent, false);
            spacer.GetComponent<LayoutElement>().preferredHeight = 10f;

            // Secao 2: Habilidades disponiveis para adicionar
            var available = new List<ClassSkillBarSlotData>();
            var seenAvailable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < barSlots.Count; i++)
            {
                ClassSkillBarSlotData s = barSlots[i];
                if (!IsEligibleRotationSlot(s))
                    continue;
                string trimmed = s.SkillId.Trim();
                if (_config.IsEnabled(trimmed) || !seenAvailable.Add(trimmed))
                    continue;
                available.Add(s);
            }

            BuildSectionHeader(_scrollContent, AutoAttackLocalizationCatalog.GetModalAvailableSectionTitle(lang), Cyan, available.Count);

            if (available.Count == 0)
            {
                BuildEmptyHintCard(_scrollContent, AutoAttackLocalizationCatalog.GetModalEmptyAvailableHint(lang));
            }
            else
            {
                for (int i = 0; i < available.Count; i++)
                    BuildAvailableSkillRow(_scrollContent, available[i], lang);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollContent);
        }

        private void BuildSectionHeader(Transform parent, string title, Color accent, int count)
        {
            var go = new GameObject("Section_" + title, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 28f;
            le.minHeight = 28f;

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var bar = NewImage(go.transform, "AccentBar", PdProceduralUiSprites.PlateFill, accent);
            bar.raycastTarget = false;
            var barLe = bar.gameObject.AddComponent<LayoutElement>();
            barLe.preferredWidth = 4f;
            barLe.preferredHeight = 18f;

            var lbl = Label(go.transform, title, 14, FontStyle.Bold, accent, TextAnchor.MiddleLeft);
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.preferredHeight = 24f;

            var badge = NewImage(go.transform, "CountBadge", PdProceduralUiSprites.PlateFill, new Color(0.05f, 0.11f, 0.21f, 0.96f));
            badge.raycastTarget = false;
            badge.pixelsPerUnitMultiplier = 3f;
            var bLe = badge.gameObject.AddComponent<LayoutElement>();
            bLe.preferredWidth = 40f;
            bLe.preferredHeight = 22f;
            Stretch(NewImage(badge.rectTransform, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(accent.r, accent.g, accent.b, 0.65f)), 0f).raycastTarget = false;
            var ct = Label(badge.transform, count.ToString(), 12, FontStyle.Bold, accent, TextAnchor.MiddleCenter);
            Fill((RectTransform)ct.transform);
        }

        private void BuildEmptyHintCard(Transform parent, string message)
        {
            var go = new GameObject("EmptyHint", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = PdProceduralUiSprites.PlateFill;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.04f, 0.07f, 0.14f, 0.72f);
            img.raycastTarget = false;
            Stretch(NewImage(go.transform, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(0.32f, 0.44f, 0.64f, 0.35f)), 0f).raycastTarget = false;

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 52f;
            le.minHeight = 48f;

            var txt = Label(go.transform, message, 13, FontStyle.Italic, SlateText, TextAnchor.MiddleCenter);
            Fill((RectTransform)txt.transform, 10f);
        }

        private void BuildActiveRotationRow(
            Transform parent,
            int index,
            int total,
            string skillId,
            ClassSkillBarSlotData slot,
            GameLanguage lang)
        {
            int tier = SkillHotbarPickerModal.TierOf(slot);
            Color tierCol = SkillHotbarPickerModal.TierColor(tier);
            bool isFirst = index == 0;
            bool isLast = index >= total - 1;

            var rowGo = new GameObject("ActiveRow_" + index, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGo.transform.SetParent(parent, false);
            var rowLe = rowGo.GetComponent<LayoutElement>();
            rowLe.preferredHeight = RowHeight;
            rowLe.minHeight = RowHeight;

            var bg = rowGo.GetComponent<Image>();
            bg.sprite = PdProceduralUiSprites.PlateFill;
            bg.type = Image.Type.Sliced;
            bg.color = isFirst
                ? new Color(0.07f, 0.16f, 0.18f, 0.96f)
                : new Color(0.055f, 0.095f, 0.19f, 0.96f);
            bg.raycastTarget = false;

            var rowBorder = Stretch(NewImage(rowGo.transform, "Border", PdProceduralUiSprites.PlateBorderSprite,
                isFirst ? new Color(GoldHi.r, GoldHi.g, GoldHi.b, 0.72f) : new Color(0.38f, 0.56f, 0.78f, 0.45f)), 0f);
            rowBorder.raycastTarget = false;
            rowBorder.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 7, 7);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Badge #N de prioridade
            var rankBg = NewImage(rowGo.transform, "RankBadge", PdProceduralUiSprites.PlateFill,
                isFirst ? new Color(0.28f, 0.20f, 0.06f, 0.98f) : new Color(0.08f, 0.14f, 0.25f, 0.98f));
            rankBg.raycastTarget = false;
            var rankLe = rankBg.gameObject.AddComponent<LayoutElement>();
            rankLe.preferredWidth = 42f;
            rankLe.preferredHeight = 42f;
            Stretch(NewImage(rankBg.rectTransform, "Border", PdProceduralUiSprites.PlateBorderSprite, isFirst ? GoldHi : Cyan), 0f).raycastTarget = false;
            var rankTxt = Label(rankBg.transform, "#" + (index + 1), 14, FontStyle.Bold, isFirst ? GoldHi : Cyan, TextAnchor.MiddleCenter);
            Fill((RectTransform)rankTxt.transform);

            // Icone real da skill
            BuildSkillIconBox(rowGo.transform, slot, tierCol, 50f);

            // Bloco nome + metadados
            BuildSkillMetaColumn(rowGo.transform, skillId, slot, lang);

            // Botao Mover para cima (PNG real)
            string capturedId = skillId;
            var upBtn = CreateIconSquareButton(
                rowGo.transform,
                "btn_up",
                _moveUpTex,
                38f,
                !isFirst,
                new Color(0.07f, 0.18f, 0.32f, 0.98f),
                Cyan,
                AutoAttackLocalizationCatalog.GetModalMoveUpTooltip(lang));
            upBtn.onClick.AddListener(() =>
            {
                if (_config.MoveUp(capturedId))
                    SaveAndRebuild();
            });

            // Botao Mover para baixo (PNG real)
            var downBtn = CreateIconSquareButton(
                rowGo.transform,
                "btn_down",
                _moveDownTex,
                38f,
                !isLast,
                new Color(0.07f, 0.18f, 0.32f, 0.98f),
                Cyan,
                AutoAttackLocalizationCatalog.GetModalMoveDownTooltip(lang));
            downBtn.onClick.AddListener(() =>
            {
                if (_config.MoveDown(capturedId))
                    SaveAndRebuild();
            });

            // Botao Remover
            var removeBtn = CreateStyledButton(
                rowGo.transform,
                "RemoveButton",
                AutoAttackLocalizationCatalog.GetModalRemoveLabel(lang),
                DangerBg,
                DangerBorder,
                DangerText,
                104f,
                38f,
                out Text remTxt,
                out _,
                out _);
            remTxt.fontSize = 12;
            var remLe = removeBtn.gameObject.AddComponent<LayoutElement>();
            remLe.preferredWidth = 104f;
            remLe.preferredHeight = 38f;
            removeBtn.onClick.AddListener(() =>
            {
                if (_config.SetSkillEnabled(capturedId, false))
                    SaveAndRebuild();
            });
        }

        private void BuildAvailableSkillRow(Transform parent, ClassSkillBarSlotData slot, GameLanguage lang)
        {
            int tier = SkillHotbarPickerModal.TierOf(slot);
            Color tierCol = SkillHotbarPickerModal.TierColor(tier);
            string capturedId = slot.SkillId.Trim();

            var rowGo = new GameObject("AvailableRow_" + capturedId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement), typeof(SkillPickerCellHover));
            rowGo.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowGo.transform;
            var rowLe = rowGo.GetComponent<LayoutElement>();
            rowLe.preferredHeight = RowHeight;
            rowLe.minHeight = RowHeight;

            var hit = rowGo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var rowBtn = rowGo.GetComponent<Button>();
            rowBtn.transition = Selectable.Transition.None;
            rowBtn.targetGraphic = hit;
            rowBtn.onClick.AddListener(() =>
            {
                if (_config.SetSkillEnabled(capturedId, true))
                    SaveAndRebuild();
            });

            var glow = Stretch(NewImage(rowRt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(Emerald.r, Emerald.g, Emerald.b, 0f)), -6f);
            glow.raycastTarget = false;
            var fill = Stretch(NewImage(rowRt, "Fill", PdProceduralUiSprites.PlateFill, new Color(0.045f, 0.085f, 0.165f, 0.94f)), 0f);
            fill.raycastTarget = false;
            var border = Stretch(NewImage(rowRt, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(0.32f, 0.50f, 0.72f, 0.48f)), 0f);
            border.raycastTarget = false;
            glow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 7, 7);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            BuildSkillIconBox(rowRt, slot, tierCol, 50f);
            BuildSkillMetaColumn(rowRt, capturedId, slot, lang);

            // Botao Adicionar com icone PNG real (icon_tut_check_ok)
            var addGo = new GameObject("AddButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            addGo.transform.SetParent(rowRt, false);
            var addRt = (RectTransform)addGo.transform;
            var addLe = addGo.GetComponent<LayoutElement>();
            addLe.preferredWidth = 132f;
            addLe.preferredHeight = 38f;

            var addHit = addGo.GetComponent<Image>();
            addHit.color = new Color(0f, 0f, 0f, 0.001f);
            var addBtn = addGo.GetComponent<Button>();
            addBtn.transition = Selectable.Transition.None;
            addBtn.targetGraphic = addHit;
            addBtn.onClick.AddListener(() =>
            {
                if (_config.SetSkillEnabled(capturedId, true))
                    SaveAndRebuild();
            });

            var addFill = Stretch(NewImage(addRt, "Fill", PdProceduralUiSprites.PlateFill, new Color(0.06f, 0.27f, 0.21f, 0.98f)), 0f);
            addFill.raycastTarget = false;
            addFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var addBd = Stretch(NewImage(addRt, "Border", PdProceduralUiSprites.PlateBorderSprite, Emerald), 0f);
            addBd.raycastTarget = false;
            addBd.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var addHlg = addGo.GetComponent<HorizontalLayoutGroup>();
            addHlg.padding = new RectOffset(10, 10, 4, 4);
            addHlg.spacing = 6f;
            addHlg.childAlignment = TextAnchor.MiddleCenter;
            addHlg.childControlWidth = false;
            addHlg.childControlHeight = false;
            addHlg.childForceExpandWidth = false;
            addHlg.childForceExpandHeight = false;

            var checkGo = new GameObject("CheckIcon", typeof(RectTransform), typeof(RawImage));
            checkGo.transform.SetParent(addRt, false);
            ((RectTransform)checkGo.transform).sizeDelta = new Vector2(18f, 18f);
            var checkImg = checkGo.GetComponent<RawImage>();
            checkImg.texture = _checkOkTex;
            checkImg.raycastTarget = false;
            checkImg.color = _checkOkTex != null ? Color.white : new Color(1f, 1f, 1f, 0f);

            var addTxt = Label(addRt, AutoAttackLocalizationCatalog.GetModalAddLabel(lang), 12, FontStyle.Bold, Emerald, TextAnchor.MiddleCenter);
            addTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            addTxt.verticalOverflow = VerticalWrapMode.Overflow;
            ((RectTransform)addTxt.transform).sizeDelta = new Vector2(Mathf.Max(64f, addTxt.preferredWidth + 4f), 24f);

            AttachHover(rowGo, glow, border, fill, rowRt, Emerald, isButton: false);
        }

        private void BuildSkillIconBox(Transform parent, ClassSkillBarSlotData slot, Color tierCol, float size)
        {
            var host = new GameObject("SkillIconHost", typeof(RectTransform), typeof(LayoutElement));
            host.transform.SetParent(parent, false);
            var le = host.GetComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;

            var hrt = (RectTransform)host.transform;
            Stretch(NewImage(hrt, "Back", PdProceduralUiSprites.PlateFill, new Color(0.02f, 0.03f, 0.07f, 1f)), 0f).raycastTarget = false;

            Texture2D tex = slot != null ? CombatSkillIconResolver.Resolve(slot.IconKey, slot.OwnerClassId) : null;
            AddRawIcon(hrt, "Icon", tex, 3f);
            Stretch(NewImage(hrt, "TierBorder", PdProceduralUiSprites.PlateBorderSprite, tierCol), 0f).raycastTarget = false;
        }

        private void BuildSkillMetaColumn(Transform parent, string fallbackSkillId, ClassSkillBarSlotData slot, GameLanguage lang)
        {
            var colGo = new GameObject("SkillInfo", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            colGo.transform.SetParent(parent, false);
            var colLe = colGo.GetComponent<LayoutElement>();
            colLe.flexibleWidth = 1f;
            colLe.preferredHeight = 50f;

            var vlg = colGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 3f;
            vlg.childAlignment = TextAnchor.MiddleLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            string rawName = slot != null && !string.IsNullOrWhiteSpace(slot.DisplayName)
                ? slot.DisplayName
                : fallbackSkillId;
            string displayName = lang == GameLanguage.BR || lang == GameLanguage.PT
                ? rawName
                : LocalizationCatalog.TranslateText(rawName, lang);

            var nameTxt = Label(colGo.transform, displayName, 15, FontStyle.Bold, new Color(1f, 0.93f, 0.66f, 1f), TextAnchor.MiddleLeft);
            nameTxt.verticalOverflow = VerticalWrapMode.Truncate;
            nameTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            string meta;
            if (slot != null)
            {
                int effMp = _unit != null && slot.MpCost > 0
                    ? AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(_unit, slot.MpCost)
                    : slot.MpCost;
                string cost = slot.TpCost > 0
                    ? slot.TpCost + " TP"
                    : (effMp > 0 ? effMp + " MP" : "0 MP");
                string cd = slot.CooldownTotalSeconds > 0.01f
                    ? string.Format("{0:0.#}s CD", slot.CooldownTotalSeconds)
                    : "0s CD";
                meta = string.Format("[Slot {0}]  {1}  {2}", slot.SlotIndex + 1, cost, cd);
            }
            else
            {
                meta = fallbackSkillId;
            }

            var metaTxt = Label(colGo.transform, meta, 12, FontStyle.Normal, SlateText, TextAnchor.MiddleLeft);
            metaTxt.verticalOverflow = VerticalWrapMode.Truncate;
            metaTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;
        }

        private Button CreateIconSquareButton(
            Transform parent,
            string name,
            Texture2D iconTex,
            float size,
            bool interactable,
            Color bg,
            Color borderColor,
            string tooltip)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;

            var hit = go.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            btn.interactable = interactable;

            var fill = Stretch(NewImage(rt, "Fill", PdProceduralUiSprites.PlateFill,
                interactable ? bg : new Color(0.05f, 0.06f, 0.10f, 0.65f)), 0f);
            fill.raycastTarget = false;
            var bd = Stretch(NewImage(rt, "Border", PdProceduralUiSprites.PlateBorderSprite,
                interactable ? new Color(borderColor.r, borderColor.g, borderColor.b, 0.85f) : new Color(0.35f, 0.42f, 0.54f, 0.35f)), 0f);
            bd.raycastTarget = false;

            var ico = AddRawIcon(rt, "Icon", iconTex, 8f);
            if (!interactable && ico != null)
                ico.color = new Color(0.65f, 0.70f, 0.80f, 0.32f);

            if (interactable)
            {
                var glow = Stretch(NewImage(rt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(borderColor.r, borderColor.g, borderColor.b, 0f)), -6f);
                glow.raycastTarget = false;
                var hv = go.AddComponent<SkillPickerCellHover>();
                hv.Glow = glow;
                hv.Border = bd;
                hv.Fill = fill;
                hv.Rect = rt;
                hv.TierColor = borderColor;
                hv.IsButton = true;
                hv.BorderBase = bd.color;
                hv.FillBase = fill.color;
                hv.GlowBase = glow.color;
            }

            var tipTrigger = go.AddComponent<RotationModalTooltipTrigger>();
            tipTrigger.Owner = this;
            tipTrigger.Anchor = rt;
            tipTrigger.Text = tooltip;

            return btn;
        }

        private Button CreateStyledButton(
            Transform parent,
            string name,
            string text,
            Color bg,
            Color border,
            Color fg,
            float width,
            float height,
            out Text labelOut,
            out Image fillOut,
            out Image borderOut)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(SkillPickerCellHover));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);

            var hit = go.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;

            var glow = Stretch(NewImage(rt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(border.r, border.g, border.b, 0f)), -8f);
            glow.raycastTarget = false;
            fillOut = Stretch(NewImage(rt, "Fill", PdProceduralUiSprites.PlateFill, bg), 0f);
            fillOut.raycastTarget = false;
            borderOut = Stretch(NewImage(rt, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(border.r, border.g, border.b, 0.90f)), 0f);
            borderOut.raycastTarget = false;

            labelOut = Label(rt, text, 13, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
            Fill((RectTransform)labelOut.transform, 6f);

            AttachHover(go, glow, borderOut, fillOut, rt, border, isButton: true);
            return btn;
        }

        private void OnClickPowerToggle()
        {
            bool on = AutoAttackToggleState.Toggle();
            SfxBus.RaisePanel("auto_attack", on);
            RefreshHeaderAndControls();
        }

        private void OnClickEnableAll()
        {
            _config.EnableAllInOrder(GetBarSlots());
            SaveAndRebuild();
        }

        private void OnClickBasicOnly()
        {
            _config.ClearAll();
            SaveAndRebuild();
        }

        private void OnClickPrimaryFooter()
        {
            if (!AutoAttackToggleState.Enabled)
            {
                AutoAttackToggleState.Enabled = true;
                SfxBus.RaisePanel("auto_attack", true);
            }
            Close();
        }

        private void SaveAndRebuild()
        {
            AutoAttackSkillRotationState.SaveFor(_session, _unit, _config);
            _onChanged?.Invoke();
            RefreshHeaderAndControls();
            RebuildScrollRows();
        }

        private void Relayout(bool force)
        {
            var rootRt = (RectTransform)transform;
            Vector2 size = rootRt.rect.size;
            if (!force && (size - _lastRootSize).sqrMagnitude < 0.25f)
                return;

            _lastRootSize = size;
            if (size.x < 10f || size.y < 10f)
                size = new Vector2(1280f, 720f);

            float w = Mathf.Clamp(size.x * 0.72f, Mathf.Min(560f, size.x - 24f), 860f);
            float h = Mathf.Clamp(size.y * 0.80f, Mathf.Min(420f, size.y - 24f), 720f);
            _card.sizeDelta = new Vector2(w, h);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_closing)
            {
                _t = Mathf.Max(0f, _t - dt / (OpenSeconds * 0.7f));
                ApplyAnimation();
                if (_t <= 0f)
                    Destroy(gameObject);
                return;
            }

            if (_session == null || _unit == null)
            {
                Close();
                return;
            }

            _t = Mathf.Min(1f, _t + dt / OpenSeconds);
            Relayout(false);
            ApplyAnimation();

            var kb = Keyboard.current;
            bool escPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || DesktopInputRouter.WasCloseModalPressed();
            if (escPressed)
                Close();
        }

        private void ApplyAnimation()
        {
            float e = 1f - (1f - _t) * (1f - _t);
            if (_group != null)
                _group.alpha = e;
            if (_card != null)
            {
                float s = 0.94f + 0.06f * e;
                _card.localScale = new Vector3(s, s, 1f);
            }
        }

        public void Close()
        {
            if (_closing)
                return;
            _closing = true;
            HideTooltip();
            if (_group != null)
                _group.blocksRaycasts = false;
            ReleaseGates();
        }

        private void CloseImmediate()
        {
            HideTooltip();
            ReleaseGates();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            AutoAttackToggleState.Changed -= HandleAutoAttackChanged;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            ReleaseGates();
        }

        private void ReleaseGates()
        {
            if (_current == this)
                _current = null;
            if (!_gateHeld)
                return;
            _gateHeld = false;
            if (_current == null)
            {
                PartyUiInputGate.Set(GateOwner, false);
                UIInputBlocker.SetSoftMenuOpen(GateOwner, false);
            }
        }

        private static RawImage AddRawIcon(Transform parent, string name, Texture2D tex, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Fill(rt, inset);
            var img = go.GetComponent<RawImage>();
            img.texture = tex;
            img.color = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        private static void AttachHover(GameObject go, Image glow, Image border, Image fill, RectTransform rect, Color tierColor, bool isButton)
        {
            var hv = go.GetComponent<SkillPickerCellHover>() ?? go.AddComponent<SkillPickerCellHover>();
            hv.Glow = glow;
            hv.Border = border;
            hv.Fill = fill;
            hv.Rect = rect;
            hv.TierColor = tierColor;
            hv.IsButton = isButton;
            hv.BorderBase = border.color;
            hv.FillBase = fill.color;
            hv.GlowBase = glow.color;
        }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return img;
        }

        private static Image Stretch(Image img, float outset)
        {
            Fill(img.rectTransform, -outset);
            return img;
        }

        private static void Fill(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        private Text Label(Transform parent, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject("Txt", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _activeFont ?? _latinFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private Font ResolveFontForLanguage(GameLanguage lang)
        {
            if (!AutoAttackLocalizationCatalog.RequiresUnicodeFallbackFont(lang))
                return _latinFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return _latinFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateOsFont(string[] candidates)
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(candidates, 14);
                if (f != null)
                    return f;
            }
            catch
            {
                // Ambiente headless/CI sem fontes OS registradas cai com seguranca em LegacyRuntime.ttf
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private sealed class RotationModalTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public AutoAttackRotationModal Owner;
            public RectTransform Anchor;
            public string Text;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Owner != null && !string.IsNullOrEmpty(Text))
                    Owner.ShowTooltip(Anchor, Text);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (Owner != null)
                    Owner.HideTooltip();
            }

            private void OnDisable()
            {
                if (Owner != null)
                    Owner.HideTooltip();
            }
        }
    }
}
