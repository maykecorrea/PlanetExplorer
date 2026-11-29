using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modelo puro do menu Atalhos (testável em EditMode, sem Canvas).
    /// A lista é o catálogo inteiro de <see cref="InputBindingMap"/>, com a tecla atual de
    /// <see cref="GameInputBindings"/> (respeita o rebind da conta).
    /// </summary>
    public static class HudShortcutsMenuModel
    {
        public readonly struct Row
        {
            public readonly bool IsGroupHeader;
            public readonly string Group;
            public readonly GameInputAction Action;
            public readonly string Label;
            public readonly string Keycap;
            public readonly string Description;
            public readonly bool CanInvoke;

            public Row(string group)
            {
                IsGroupHeader = true;
                Group = group ?? "";
                Action = default;
                Label = group ?? "";
                Keycap = "";
                Description = "";
                CanInvoke = false;
            }

            public Row(GameInputActionInfo info, string keycap)
            {
                IsGroupHeader = false;
                Group = info.Group ?? "";
                Action = info.Action;
                Label = info.Label ?? "";
                Keycap = keycap ?? "";
                Description = info.TooltipText;
                CanInvoke = GameplayShortcutRouter.IsSafeToInvokeFromMenu(info.Action);
            }
        }

        public static List<Row> BuildRows(InputBindingMap map = null)
        {
            var rows = new List<Row>(InputBindingMap.Catalog.Length + 8);
            string lastGroup = null;
            for (int i = 0; i < InputBindingMap.Catalog.Length; i++)
            {
                var info = InputBindingMap.Catalog[i];
                if (!string.Equals(info.Group, lastGroup, StringComparison.Ordinal))
                {
                    rows.Add(new Row(info.Group));
                    lastGroup = info.Group;
                }
                string cap = map != null ? map.KeycapOf(info.Action) : GameInputBindings.KeycapOf(info.Action);
                rows.Add(new Row(info, cap));
            }
            return rows;
        }

        public static bool CoversEveryAction(IList<Row> rows)
        {
            if (rows == null) return false;
            foreach (GameInputAction action in Enum.GetValues(typeof(GameInputAction)))
            {
                bool found = false;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (!rows[i].IsGroupHeader && rows[i].Action.Equals(action)) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }

        public static int IndexOfAction(IList<Row> rows, GameInputAction action)
        {
            if (rows == null) return -1;
            for (int i = 0; i < rows.Count; i++)
                if (!rows[i].IsGroupHeader && rows[i].Action.Equals(action)) return i;
            return -1;
        }

        /// <summary>Próxima linha clicável (pula cabeçalhos de grupo), com wrap.</summary>
        public static int StepSelectable(IList<Row> rows, int from, int direction)
        {
            if (rows == null || rows.Count == 0) return -1;
            int dir = direction >= 0 ? 1 : -1;
            int i = from;
            for (int n = 0; n < rows.Count; n++)
            {
                i = (i + dir + rows.Count) % rows.Count;
                if (!rows[i].IsGroupHeader) return i;
            }
            return from;
        }

        /// <summary>
        /// Coluna esquerda: Movimento, Câmera e Combate (WASD, Shift, Q/E, Space, 1–8, R).
        /// Coluna direita: Mundo, Geral, Superfície e Interface. Toda ação aparece em uma das duas.
        /// </summary>
        public static bool IsLeftColumnGroup(string group)
        {
            return group == "Movimento"
                || group == "Câmera"
                || group == "Combate";
        }

        public static void SplitColumns(IList<Row> rows, List<int> leftIndices, List<int> rightIndices)
        {
            if (leftIndices == null) throw new ArgumentNullException(nameof(leftIndices));
            if (rightIndices == null) throw new ArgumentNullException(nameof(rightIndices));
            leftIndices.Clear();
            rightIndices.Clear();
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                if (IsLeftColumnGroup(rows[i].Group)) leftIndices.Add(i);
                else rightIndices.Add(i);
            }
        }
    }

    /// <summary>
    /// Botão "Atalhos" em moldura 2D (HudUiKit) que abre a lista de todos os atalhos,
    /// com keycap atual, tooltip em moldura (nunca o tooltip padrão do Unity) e ativação segura.
    /// </summary>
    public sealed class HudShortcutsMenu : MonoBehaviour
    {
        public const string RootName = "HudShortcutsMenu";
        public const string ButtonName = "AtalhosToggleButton";
        public const string ListName = "AtalhosDropdownList";
        public const string TooltipName = "AtalhosTooltipAlert";
        public const string TitleLabel = "ATALHOS";
        public const string SubtitleLabel = "Passe o mouse para ver o que cada um faz";
        public const float PanelWidth = 780f;
        public const float PanelHeight = 820f;
        public const float TooltipMinWidth = 400f;
        public const float TooltipPad = 14f;

        // Placa de ouro do login (1176×332, ~3,5:1): no tamanho da proporção da arte a moldura fica grossa
        // e sem a caixa azul vazia da frame_deity_gold esticada.
        public const float ButtonW = 172f;
        public const float ButtonH = 50f;
        /// <summary>Janela interna da placa (L,B,R,T): o texto ocupa o miolo dourado, quase até a borda.</summary>
        public static readonly Vector4 ButtonPlateInset = new Vector4(0.075f, 0.20f, 0.075f, 0.20f);
        const float RowH = 30f;
        const float HeaderH = 22f;
        const float ScrollTrackW = 16f;

        public static HudShortcutsMenu Instance { get; private set; }

        public static bool IsAnyOpen => Instance != null && Instance.IsOpen;
        public static bool IsAnyBlockingInput => IsAnyOpen;

        /// <summary>Se o menu está aberto, fecha e devolve true (Esc / B do controle não abrem as configurações).</summary>
        public static bool TryConsumeCancel()
        {
            if (Instance == null || !Instance.IsOpen) return false;
            if (GameInputBindings.IsListening) return false;
            if (!GameInputBindings.WasPressed(GameInputAction.Cancel)
                && (Gamepad.current == null || !Gamepad.current.buttonEast.wasPressedThisFrame))
                return false;
            Instance.SetOpen(false);
            return true;
        }

        Font _font;
        Func<GameplayShortcutHost> _hostFactory;
        GameObject _listGo;
        RectTransform _listRt;
        RectTransform _contentRt;
        RectTransform _leftCol;
        RectTransform _rightCol;
        ScrollRect _scroll;
        GameObject _tooltipGo;
        RectTransform _tooltipRt;
        RectTransform _tooltipInner;
        Text _tooltipTitle;
        Text _tooltipBody;
        Text _tooltipHint;
        LayoutElement _tooltipBodyLe;
        readonly List<HudShortcutsMenuModel.Row> _rows = new List<HudShortcutsMenuModel.Row>();
        readonly List<GameObject> _rowGos = new List<GameObject>();
        readonly List<Text> _rowLabels = new List<Text>();
        readonly List<RowHighlight> _highlights = new List<RowHighlight>();
        int _highlight = -1;
        bool _built;
        Sprite _goldFill;
        Sprite _goldGlow;

        public bool IsOpen => _listGo != null && _listGo.activeSelf;
        public int HighlightedIndex => _highlight;
        public IReadOnlyList<HudShortcutsMenuModel.Row> Rows => _rows;

        public static HudShortcutsMenu Install(Transform canvasRoot, Font font, Func<GameplayShortcutHost> hostFactory = null)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<HudShortcutsMenu>(true);
            if (existing != null)
            {
                existing._hostFactory = hostFactory ?? existing._hostFactory;
                existing._font = font ?? existing._font;
                if (!existing._built) existing.Build();
                else existing.RebuildRows();
                return existing;
            }

            var go = new GameObject(RootName, typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var menu = go.AddComponent<HudShortcutsMenu>();
            menu._font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            menu._hostFactory = hostFactory;
            menu.Build();
            return menu;
        }

        public void SetHostFactory(Func<GameplayShortcutHost> hostFactory)
        {
            _hostFactory = hostFactory;
        }

        void OnEnable()
        {
            Instance = this;
            GameInputBindings.Changed += RebuildRows;
        }

        void OnDisable()
        {
            GameInputBindings.Changed -= RebuildRows;
            if (Instance == this) Instance = null;
        }

        void OnDestroy()
        {
            ReleaseSprite(ref _goldFill);
            ReleaseSprite(ref _goldGlow);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (GameInputBindings.IsTextInputFocused()) return;
            HandleGamepadNavigation();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            if (_listGo == null) return;
            _listGo.SetActive(open);
            if (open)
            {
                RebuildRows();
                if (_highlight < 0) _highlight = HudShortcutsMenuModel.StepSelectable(_rows, -1, 1);
                ApplyHighlight();
                ShowTooltipFor(_highlight);
                Canvas.ForceUpdateCanvases();
                ScrollToHighlighted();
            }
            else
            {
                HideTooltip();
            }
        }

        public void HighlightRow(int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            if (_rows[index].IsGroupHeader)
                index = HudShortcutsMenuModel.StepSelectable(_rows, index, 1);
            _highlight = index;
            ApplyHighlight();
            ShowTooltipFor(_highlight);
            ScrollToHighlighted();
        }

        public void HighlightAction(GameInputAction action)
        {
            int i = HudShortcutsMenuModel.IndexOfAction(_rows, action);
            if (i >= 0) HighlightRow(i);
        }

        void Build()
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureHighlightSprites();

            bool hasPlate = HudUiKit.LoadTexture(HudUiKit.TexLoginGoldButton) != null;
            var btn = HudUiKit.CreateFramedRect(transform, ButtonName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -16f), new Vector2(ButtonW, ButtonH),
                hasPlate ? HudUiKit.TexLoginGoldButton : HudUiKit.TexDeityGold);
            if (!hasPlate) AddFill(btn.transform, new Color(0.10f, 0.08f, 0.05f, 0.72f));
            var btnHost = HudUiKit.CreateInsetHost(btn.transform, "LabelHost", hasPlate ? ButtonPlateInset : HudUiKit.InsetDeity);
            // Texto escuro na placa de ouro (igual ao "Próximo" do tutorial), ajustado para encher o miolo.
            var btnLabel = CreateText(btnHost, "Label", "ATALHOS", 20, FontStyle.Bold,
                hasPlate ? PDDesignSystem.GoldTextDark : new Color(1f, 0.93f, 0.72f), TextAnchor.MiddleCenter);
            btnLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            btnLabel.verticalOverflow = VerticalWrapMode.Truncate;
            btnLabel.resizeTextForBestFit = true;
            btnLabel.resizeTextMinSize = 14;
            btnLabel.resizeTextMaxSize = 22;
            if (hasPlate)
            {
                var sh = btnLabel.GetComponent<Shadow>();
                if (sh != null) sh.effectColor = new Color(1f, 0.92f, 0.65f, 0.45f); // brilho claro, não sombra preta
            }
            var btnImg = btn.AddComponent<Image>();
            btnImg.sprite = HudUiKit.WhiteSprite;
            btnImg.color = new Color(1f, 1f, 1f, 0.01f);
            btnImg.raycastTarget = true;
            var btnClick = btn.AddComponent<Button>();
            btnClick.transition = Selectable.Transition.None;
            btnClick.targetGraphic = btnImg;
            btnClick.onClick.AddListener(Toggle);

            _listGo = HudUiKit.CreateFramedRect(transform, ListName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -16f - ButtonH - 8f), new Vector2(PanelWidth, PanelHeight), HudUiKit.TexPanelMain);
            _listRt = (RectTransform)_listGo.transform;
            AddFill(_listGo.transform, new Color(0.05f, 0.045f, 0.03f, 0.94f));

            var title = CreateText(_listRt, "PanelTitle", TitleLabel, 22, FontStyle.Bold,
                new Color(1f, 0.90f, 0.58f), TextAnchor.MiddleCenter);
            var titleRt = title.rectTransform;
            titleRt.anchorMin = new Vector2(0.12f, 1f);
            titleRt.anchorMax = new Vector2(0.88f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(0f, 36f);
            titleRt.offsetMin = new Vector2(titleRt.offsetMin.x, titleRt.offsetMin.y);
            titleRt.offsetMax = new Vector2(titleRt.offsetMax.x, 0f);
            titleRt.anchoredPosition = new Vector2(0f, -22f);

            var divider = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
            var divRt = divider.GetComponent<RectTransform>();
            divRt.SetParent(_listRt, false);
            divRt.anchorMin = new Vector2(0.14f, 1f);
            divRt.anchorMax = new Vector2(0.86f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.sizeDelta = new Vector2(0f, 2f);
            divRt.anchoredPosition = new Vector2(0f, -60f);
            var divImg = divider.GetComponent<Image>();
            divImg.sprite = _goldFill != null ? _goldFill : HudUiKit.WhiteSprite;
            divImg.color = new Color(1f, 0.84f, 0.42f, 0.90f);
            divImg.raycastTarget = false;

            var subtitle = CreateText(_listRt, "PanelSubtitle", SubtitleLabel, 12, FontStyle.Italic,
                new Color(0.82f, 0.74f, 0.52f, 0.95f), TextAnchor.MiddleCenter);
            var subRt = subtitle.rectTransform;
            subRt.anchorMin = new Vector2(0.10f, 1f);
            subRt.anchorMax = new Vector2(0.90f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.sizeDelta = new Vector2(0f, 24f);
            subRt.anchoredPosition = new Vector2(0f, -64f);
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;

            // InsetPanelMain já recua a moldura (11% topo/base). Sem offset extra:
            // a lista começa logo abaixo do subtítulo e vai até o inset inferior.
            var listHost = HudUiKit.CreateInsetHost(_listGo.transform, "ListInner", HudUiKit.InsetPanelMain);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewportGo.transform.SetParent(listHost, false);
            var vpRt = (RectTransform)viewportGo.transform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(2f, 2f);
            vpRt.offsetMax = new Vector2(-ScrollTrackW - 6f, 0f);
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.sprite = HudUiKit.WhiteSprite;
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            vpImg.raycastTarget = true;
            viewportGo.GetComponent<Mask>().showMaskGraphic = false;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _contentRt = (RectTransform)contentGo.transform;
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.sizeDelta = new Vector2(0f, 0f);

            _leftCol = MakeColumn(_contentRt, "LeftColumn", 0f, 0.5f, -6f);
            _rightCol = MakeColumn(_contentRt, "RightColumn", 0.5f, 1f, 0f);

            var track = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            var trackRt = track.GetComponent<RectTransform>();
            trackRt.SetParent(listHost, false);
            trackRt.anchorMin = new Vector2(1f, 0f);
            trackRt.anchorMax = new Vector2(1f, 1f);
            trackRt.pivot = new Vector2(1f, 0.5f);
            trackRt.sizeDelta = new Vector2(ScrollTrackW, 0f);
            trackRt.anchoredPosition = Vector2.zero;
            var trackImg = track.GetComponent<Image>();
            trackImg.sprite = HudUiKit.WhiteSprite;
            trackImg.color = new Color(0.10f, 0.08f, 0.05f, 0.92f);
            trackImg.raycastTarget = true;
            AddGoldFrame(trackRt);

            var handleArea = new GameObject("SlidingArea", typeof(RectTransform));
            var areaRt = handleArea.GetComponent<RectTransform>();
            areaRt.SetParent(trackRt, false);
            Stretch(areaRt);
            areaRt.offsetMin = new Vector2(3f, 4f);
            areaRt.offsetMax = new Vector2(-3f, -4f);

            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            var handleRt = handle.GetComponent<RectTransform>();
            handleRt.SetParent(areaRt, false);
            Stretch(handleRt);
            var handleImg = handle.GetComponent<Image>();
            handleImg.sprite = _goldFill != null ? _goldFill : HudUiKit.WhiteSprite;
            handleImg.color = new Color(1f, 0.86f, 0.48f, 0.95f);

            var scrollbar = track.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handleImg;
            scrollbar.transition = Selectable.Transition.None;

            _scroll = _listGo.AddComponent<ScrollRect>();
            _scroll.viewport = vpRt;
            _scroll.content = _contentRt;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 28f;
            _scroll.verticalScrollbar = scrollbar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            _scroll.verticalScrollbarSpacing = 4f;

            BuildTooltip();
            RebuildRows();
            _listGo.SetActive(false);
            _built = true;
        }

        static RectTransform MakeColumn(RectTransform parent, string name, float xMin, float xMax, float widthPad)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(xMin, 1f);
            rt.anchorMax = new Vector2(xMax, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(widthPad, 0f);
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 1f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(2, 6, 0, 8);
            var fitter = go.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public void RebuildRows()
        {
            for (int i = 0; i < _rowGos.Count; i++)
                if (_rowGos[i] != null) DestroyGo(_rowGos[i]);
            _rowGos.Clear();
            _rowLabels.Clear();
            _highlights.Clear();
            _rows.Clear();
            _rows.AddRange(HudShortcutsMenuModel.BuildRows());
            if (_contentRt == null || _leftCol == null || _rightCol == null) return;

            for (int i = 0; i < _rows.Count; i++)
            {
                _rowGos.Add(null);
                _rowLabels.Add(null);
                _highlights.Add(null);
            }

            var left = new List<int>();
            var right = new List<int>();
            HudShortcutsMenuModel.SplitColumns(_rows, left, right);
            for (int n = 0; n < left.Count; n++) AddRowVisual(_leftCol, left[n]);
            for (int n = 0; n < right.Count; n++) AddRowVisual(_rightCol, right[n]);

            LayoutRebuilder.ForceRebuildLayoutImmediate(_leftCol);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rightCol);
            float h = Mathf.Max(
                LayoutUtility.GetPreferredHeight(_leftCol),
                LayoutUtility.GetPreferredHeight(_rightCol),
                _leftCol.rect.height,
                _rightCol.rect.height);
            _contentRt.sizeDelta = new Vector2(0f, h);
        }

        void AddRowVisual(RectTransform col, int index)
        {
            var row = _rows[index];
            if (row.IsGroupHeader)
            {
                var header = new GameObject("Group_" + row.Group, typeof(RectTransform), typeof(LayoutElement), typeof(Image));
                header.transform.SetParent(col, false);
                header.GetComponent<LayoutElement>().preferredHeight = HeaderH;
                header.GetComponent<LayoutElement>().minHeight = HeaderH;
                header.GetComponent<Image>().color = Color.clear;
                header.GetComponent<Image>().raycastTarget = false;
                CreateText(header.transform, "Grp", row.Group.ToUpperInvariant(), 13, FontStyle.Bold,
                    new Color(0.92f, 0.78f, 0.42f), TextAnchor.MiddleLeft);
                var line = new GameObject("Rule", typeof(RectTransform), typeof(Image));
                var lrt = line.GetComponent<RectTransform>();
                lrt.SetParent(header.transform, false);
                lrt.anchorMin = new Vector2(0f, 0f);
                lrt.anchorMax = new Vector2(1f, 0f);
                lrt.pivot = new Vector2(0.5f, 0f);
                lrt.sizeDelta = new Vector2(-10f, 1f);
                lrt.anchoredPosition = new Vector2(0f, 1f);
                line.GetComponent<Image>().sprite = HudUiKit.WhiteSprite;
                line.GetComponent<Image>().color = new Color(0.82f, 0.64f, 0.28f, 0.55f);
                line.GetComponent<Image>().raycastTarget = false;
                _rowGos[index] = header;
                return;
            }

            var rowGo = new GameObject("Row_" + row.Action, typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
            rowGo.transform.SetParent(col, false);
            var le = rowGo.GetComponent<LayoutElement>();
            le.preferredHeight = RowH;
            le.minHeight = RowH;
            var hit = rowGo.GetComponent<Image>();
            hit.sprite = HudUiKit.WhiteSprite;
            hit.color = new Color(1f, 1f, 1f, 0.01f);
            hit.raycastTarget = true;
            var highlight = RowHighlight.Attach((RectTransform)rowGo.transform, _goldFill, _goldGlow);
            highlight.SetSelected(false);
            var btn = rowGo.GetComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            int idx = index;
            btn.onClick.AddListener(() => OnRowClicked(idx));
            var ev = rowGo.AddComponent<HudShortcutsRowPointer>();
            ev.Index = idx;
            ev.Owner = this;

            var keyFrame = HudUiKit.CreateFramedRect(rowGo.transform, "Keycap",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(86f, 26f), HudUiKit.TexCardSlot);
            AddFill(keyFrame.transform, new Color(0.08f, 0.07f, 0.05f, 0.92f));
            var keyHost = HudUiKit.CreateInsetHost(keyFrame.transform, "Cap", HudUiKit.InsetCardSlot);
            CreateText(keyHost, "CapTxt", row.Keycap, 12, FontStyle.Bold,
                new Color(1f, 0.93f, 0.72f), TextAnchor.MiddleCenter);

            var label = CreateText(rowGo.transform, "Name", row.Label, 14, FontStyle.Normal,
                new Color(0.93f, 0.89f, 0.78f), TextAnchor.MiddleLeft);
            var nameRt = label.rectTransform;
            nameRt.anchorMin = Vector2.zero;
            nameRt.anchorMax = Vector2.one;
            nameRt.offsetMin = new Vector2(96f, 1f);
            nameRt.offsetMax = new Vector2(-6f, -1f);

            _rowGos[index] = rowGo;
            _rowLabels[index] = label;
            _highlights[index] = highlight;
        }

        void BuildTooltip()
        {
            // frame_panel_main (insets ~5.5%/11%) em vez do banner (~16%/36%),
            // para o texto nunca tocar a moldura nem invadir o rodapé.
            _tooltipGo = HudUiKit.CreateFramedRect(transform, TooltipName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f - PanelWidth - 12f, -16f - ButtonH - 8f),
                new Vector2(TooltipMinWidth, 200f), HudUiKit.TexPanelMain);
            _tooltipRt = (RectTransform)_tooltipGo.transform;
            AddFill(_tooltipGo.transform, new Color(0.07f, 0.06f, 0.04f, 0.97f));
            _tooltipInner = HudUiKit.CreateInsetHost(_tooltipGo.transform, "TipInner", HudUiKit.InsetPanelMain);

            var pad = new GameObject("Pad", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var padRt = pad.GetComponent<RectTransform>();
            padRt.SetParent(_tooltipInner, false);
            Stretch(padRt);
            padRt.offsetMin = new Vector2(TooltipPad, TooltipPad);
            padRt.offsetMax = new Vector2(-TooltipPad, -TooltipPad);
            var vlg = pad.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = pad.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tooltipTitle = CreateText(padRt, "TipTitle", "", 16, FontStyle.Bold,
                new Color(1f, 0.90f, 0.58f), TextAnchor.UpperLeft);
            _tooltipTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipTitle.gameObject.AddComponent<LayoutElement>().minHeight = 20f;

            _tooltipBody = CreateText(padRt, "TipBody", "", 14, FontStyle.Normal,
                new Color(0.90f, 0.86f, 0.76f), TextAnchor.UpperLeft);
            _tooltipBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipBody.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipBody.lineSpacing = 1.05f;
            _tooltipBodyLe = _tooltipBody.gameObject.AddComponent<LayoutElement>();
            _tooltipBodyLe.minHeight = 20f;
            _tooltipBodyLe.flexibleHeight = 0f;

            _tooltipHint = CreateText(padRt, "TipHint", "", 12, FontStyle.Italic,
                new Color(0.78f, 0.70f, 0.48f), TextAnchor.UpperLeft);
            _tooltipHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipHint.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipHint.gameObject.AddComponent<LayoutElement>().minHeight = 16f;

            var cg = _tooltipGo.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            _tooltipGo.SetActive(false);
        }

        internal void OnRowHover(int index) => HighlightRow(index);

        internal void OnRowClicked(int index)
        {
            if (index < 0 || index >= _rows.Count || _rows[index].IsGroupHeader) return;
            HighlightRow(index);
            var row = _rows[index];
            if (!row.CanInvoke) return;
            var host = _hostFactory != null ? _hostFactory() : ResolveHostFallback();
            if (GameplayShortcutRouter.TryInvokeSafe(host, row.Action))
                SetOpen(false);
        }

        GameplayShortcutHost ResolveHostFallback()
        {
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null) return boot.BuildShortcutHost();
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (khar != null) return khar.BuildShortcutHost();
            var ship = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
            if (ship != null) return ship.BuildShortcutHost();
            return null;
        }

        void HandleGamepadNavigation()
        {
            var gp = Gamepad.current;
            int dir = 0;
            if (GameInputBindings.WasPressed(GameInputAction.MoveForward) || (gp != null && gp.dpad.up.wasPressedThisFrame))
                dir = -1;
            else if (GameInputBindings.WasPressed(GameInputAction.MoveBack) || (gp != null && gp.dpad.down.wasPressedThisFrame))
                dir = 1;
            if (dir != 0)
            {
                _highlight = HudShortcutsMenuModel.StepSelectable(_rows, _highlight, dir);
                ApplyHighlight();
                ShowTooltipFor(_highlight);
                ScrollToHighlighted();
                return;
            }
            if (GameInputBindings.WasPressed(GameInputAction.Interact)
                || GameInputBindings.WasPressed(GameInputAction.Confirm)
                || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame)))
                OnRowClicked(_highlight);
        }

        void ApplyHighlight()
        {
            for (int i = 0; i < _highlights.Count; i++)
            {
                bool on = i == _highlight && _highlights[i] != null;
                if (_highlights[i] != null) _highlights[i].SetSelected(on);
                if (_rowLabels[i] != null)
                    _rowLabels[i].color = on
                        ? new Color(1f, 0.97f, 0.86f, 1f)
                        : new Color(0.93f, 0.89f, 0.78f, 1f);
            }
        }

        void ScrollToHighlighted()
        {
            if (_scroll == null || _highlight < 0 || _highlight >= _rowGos.Count) return;
            var go = _rowGos[_highlight];
            if (go == null || _contentRt == null) return;
            Canvas.ForceUpdateCanvases();
            var row = (RectTransform)go.transform;
            float contentH = _contentRt.rect.height;
            float viewH = _scroll.viewport != null ? _scroll.viewport.rect.height : 0f;
            if (contentH <= viewH + 1f)
            {
                _scroll.verticalNormalizedPosition = 1f;
                return;
            }
            // Começa no topo (o ScrollRect nasce em 0 = base, o que escondia Movimento).
            if (_scroll.verticalNormalizedPosition <= 0f)
                _scroll.verticalNormalizedPosition = 1f;
            float range = contentH - viewH;
            float viewTop = (1f - _scroll.verticalNormalizedPosition) * range;
            float rowTop = Mathf.Abs(row.anchoredPosition.y);
            float rowBottom = rowTop + Mathf.Max(row.rect.height, RowH);
            if (rowTop < viewTop) viewTop = rowTop;
            else if (rowBottom > viewTop + viewH) viewTop = rowBottom - viewH;
            viewTop = Mathf.Clamp(viewTop, 0f, range);
            _scroll.verticalNormalizedPosition = 1f - viewTop / range;
        }

        void ShowTooltipFor(int index)
        {
            if (_tooltipGo == null) return;
            if (index < 0 || index >= _rows.Count || _rows[index].IsGroupHeader)
            {
                HideTooltip();
                return;
            }
            var row = _rows[index];
            _tooltipTitle.text = row.Label;
            _tooltipBody.text = row.Description;
            _tooltipHint.text = row.CanInvoke
                ? "Clique ou [A] para abrir."
                : "Só consulta — este atalho não dispara pelo menu.";
            _tooltipGo.SetActive(true);

            var inset = HudUiKit.InsetPanelMain;
            float frameW = TooltipMinWidth;
            float innerW = frameW * (1f - inset.x - inset.z) - TooltipPad * 2f;
            if (_tooltipBodyLe != null) _tooltipBodyLe.preferredWidth = innerW;
            _tooltipRt.sizeDelta = new Vector2(frameW, 240f);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipInner);
            var pad = _tooltipInner.Find("Pad") as RectTransform;
            if (pad != null) LayoutRebuilder.ForceRebuildLayoutImmediate(pad);
            float innerH = pad != null ? LayoutUtility.GetPreferredHeight(pad) : 80f;
            innerH += TooltipPad * 2f + 4f;
            float frameH = innerH / Mathf.Max(0.35f, 1f - inset.y - inset.w);
            frameH = Mathf.Clamp(frameH, 140f, 420f);
            _tooltipRt.sizeDelta = new Vector2(frameW, frameH);

            RectTransform rowRt = null;
            if (index < _rowGos.Count && _rowGos[index] != null)
                rowRt = (RectTransform)_rowGos[index].transform;
            _tooltipRt.anchoredPosition = TooltipAnchoredPos(rowRt, frameW, frameH);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Canto superior direito do tooltip (âncora e pivot 1,1 no root do menu):
        /// à esquerda do painel, alinhado ao topo da linha, preso na tela.
        /// </summary>
        Vector2 TooltipAnchoredPos(RectTransform rowRt, float frameW, float frameH)
        {
            var parentRt = transform as RectTransform;
            float parentH = parentRt != null && parentRt.rect.height > 1f ? parentRt.rect.height : 1080f;
            float parentW = parentRt != null && parentRt.rect.width > 1f ? parentRt.rect.width : 1920f;
            const float margin = 12f;
            float x = -16f - PanelWidth - 10f;
            float y = -16f - ButtonH - 8f;
            if (rowRt != null && parentRt != null)
            {
                Vector3 world = rowRt.TransformPoint(new Vector3(0f, rowRt.rect.yMax, 0f));
                Vector3 local = parentRt.InverseTransformPoint(world);
                // InverseTransformPoint é relativo ao pivot do root (centro);
                // anchoredPosition (âncora 1,1) é relativo ao canto superior direito.
                y = local.y - parentRt.rect.yMax;
            }
            if (y > -margin) y = -margin;
            if (y - frameH < -parentH + margin) y = -parentH + margin + frameH;
            if (x - frameW < -parentW + margin) x = -parentW + margin + frameW;
            if (x > -margin) x = -margin;
            return new Vector2(x, y);
        }

        void HideTooltip()
        {
            if (_tooltipGo != null) _tooltipGo.SetActive(false);
        }

        void EnsureHighlightSprites()
        {
            if (_goldFill == null)
                _goldFill = MakeHorizontalGradient(64, 8,
                    new Color(0.55f, 0.38f, 0.10f, 0.28f),
                    new Color(0.98f, 0.84f, 0.42f, 0.16f),
                    new Color(0.48f, 0.32f, 0.08f, 0.26f));
            if (_goldGlow == null)
                _goldGlow = MakeSoftGlow(64, 16, new Color(0.95f, 0.78f, 0.32f, 0.22f));
        }

        static Sprite MakeHorizontalGradient(int w, int h, Color left, Color mid, Color right)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < h; y++)
            {
                float v = h <= 1 ? 0.5f : y / (float)(h - 1);
                float lift = 1f - Mathf.Abs(v - 0.5f) * 0.45f;
                for (int x = 0; x < w; x++)
                {
                    float u = w <= 1 ? 0.5f : x / (float)(w - 1);
                    Color c = u < 0.5f
                        ? Color.Lerp(left, mid, u * 2f)
                        : Color.Lerp(mid, right, (u - 0.5f) * 2f);
                    c.a *= lift;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeSoftGlow(int w, int h, Color tint)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs(x - cx) / Mathf.Max(1f, cx);
                    float ny = Mathf.Abs(y - cy) / Mathf.Max(1f, cy);
                    float d = Mathf.Max(nx, ny * 0.65f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(tint.r, tint.g, tint.b, tint.a * a));
                }
            }
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static void AddFill(Transform parent, Color color)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.SetAsFirstSibling();
            Stretch(rt);
            var img = go.GetComponent<Image>();
            img.sprite = HudUiKit.WhiteSprite;
            img.color = color;
            img.raycastTarget = false;
        }

        static void AddGoldFrame(RectTransform target)
        {
            MakeEdge(target, "TrackN", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f));
            MakeEdge(target, "TrackS", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f));
            MakeEdge(target, "TrackW", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0f));
            MakeEdge(target, "TrackE", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0f));
        }

        static Image MakeEdge(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = HudUiKit.WhiteSprite;
            img.color = new Color(0.92f, 0.74f, 0.32f, 0.85f);
            img.raycastTarget = false;
            return img;
        }

        sealed class RowHighlight
        {
            public Image Glow;
            public Image Fill;
            public Image[] Edges;

            public static RowHighlight Attach(RectTransform row, Sprite fill, Sprite glow)
            {
                var h = new RowHighlight();
                h.Glow = MakeLayer(row, "Glow", glow, new Color(1f, 0.86f, 0.45f, 0.20f), new Vector2(-3f, -2f), new Vector2(3f, 2f));
                h.Fill = MakeLayer(row, "Fill", fill, Color.white, Vector2.zero, Vector2.zero);
                h.Edges = new[]
                {
                    MakeEdge(row, "EdgeN", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f)),
                    MakeEdge(row, "EdgeS", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f)),
                    MakeEdge(row, "EdgeW", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0f)),
                    MakeEdge(row, "EdgeE", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0f)),
                };
                return h;
            }

            static Image MakeLayer(RectTransform row, string name, Sprite sprite, Color color, Vector2 offMin, Vector2 offMax)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(row, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = offMin;
                rt.offsetMax = offMax;
                rt.SetAsFirstSibling();
                var img = go.GetComponent<Image>();
                img.sprite = sprite != null ? sprite : HudUiKit.WhiteSprite;
                img.type = Image.Type.Simple;
                img.color = color;
                img.raycastTarget = false;
                go.SetActive(false);
                return img;
            }

            public void SetSelected(bool on)
            {
                if (Glow != null) Glow.gameObject.SetActive(on);
                if (Fill != null) Fill.gameObject.SetActive(on);
                if (Edges == null) return;
                for (int i = 0; i < Edges.Length; i++)
                {
                    if (Edges[i] != null) Edges[i].gameObject.SetActive(on);
                }
            }
        }

        Text CreateText(Transform parent, string name, string content, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = _font != null ? _font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.text = content ?? "";
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void DestroyGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        static void ReleaseSprite(ref Sprite sprite)
        {
            if (sprite == null) return;
            var tex = sprite.texture;
            if (Application.isPlaying)
            {
                Destroy(sprite);
                if (tex != null) Destroy(tex);
            }
            else
            {
                DestroyImmediate(sprite);
                if (tex != null) DestroyImmediate(tex);
            }
            sprite = null;
        }
    }

    /// <summary>Hover do mouse numa linha do menu Atalhos (não usa o tooltip padrão do Unity).</summary>
    public sealed class HudShortcutsRowPointer : MonoBehaviour, IPointerEnterHandler
    {
        public int Index;
        public HudShortcutsMenu Owner;

        public void OnPointerEnter(PointerEventData eventData)
        {
            Owner?.OnRowHover(Index);
        }
    }
}
