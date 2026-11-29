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

        private Font _font;
        private Func<GameplayShortcutHost> _hostFactory;
        private GameObject _listGo;
        private RectTransform _listRt;
        private RectTransform _contentRt;
        private GameObject _tooltipGo;
        private RectTransform _tooltipRt;
        private Text _tooltipTitle;
        private Text _tooltipBody;
        private Text _tooltipHint;
        private Text _buttonLabel;
        private readonly List<HudShortcutsMenuModel.Row> _rows = new List<HudShortcutsMenuModel.Row>();
        private readonly List<GameObject> _rowGos = new List<GameObject>();
        private readonly List<Text> _keycapTexts = new List<Text>();
        private readonly List<Image> _rowHighlights = new List<Image>();
        private int _highlight = -1;
        private bool _built;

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

        private void OnEnable()
        {
            Instance = this;
            GameInputBindings.Changed += RebuildRows;
        }

        private void OnDisable()
        {
            GameInputBindings.Changed -= RebuildRows;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen) return;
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
            }
            else
            {
                HideTooltip();
            }
        }

        /// <summary>Destaque usado pela captura e pelos testes.</summary>
        public void HighlightRow(int index)
        {
            if (index < 0 || index >= _rows.Count) return;
            if (_rows[index].IsGroupHeader)
                index = HudShortcutsMenuModel.StepSelectable(_rows, index, 1);
            _highlight = index;
            ApplyHighlight();
            ShowTooltipFor(_highlight);
        }

        public void HighlightAction(GameInputAction action)
        {
            int i = HudShortcutsMenuModel.IndexOfAction(_rows, action);
            if (i >= 0) HighlightRow(i);
        }

        private void Build()
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var btn = HudUiKit.CreateFramedRect(transform, ButtonName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -16f), new Vector2(220f, 64f), HudUiKit.TexDeityGold);
            var btnHost = HudUiKit.CreateInsetHost(btn.transform, "LabelHost", HudUiKit.InsetDeity);
            _buttonLabel = CreateText(btnHost, "AtalhosLbl", "ATALHOS", 18, FontStyle.Bold,
                new Color(1f, 0.92f, 0.62f), TextAnchor.MiddleCenter);
            var btnClick = btn.AddComponent<Button>();
            var btnImg = btn.AddComponent<Image>();
            btnImg.color = new Color(0f, 0f, 0f, 0.01f);
            btnImg.sprite = HudUiKit.WhiteSprite;
            btnImg.raycastTarget = true;
            btnClick.targetGraphic = btnImg;
            btnClick.onClick.AddListener(Toggle);

            _listGo = HudUiKit.CreateFramedRect(transform, ListName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -84f), new Vector2(440f, 640f), HudUiKit.TexPanelMain);
            _listRt = (RectTransform)_listGo.transform;
            var listHost = HudUiKit.CreateInsetHost(_listGo.transform, "ListInner", HudUiKit.InsetPanelMain);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewportGo.transform.SetParent(listHost, false);
            var vpRt = (RectTransform)viewportGo.transform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-4f, -4f);
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.sprite = HudUiKit.WhiteSprite;
            vpImg.color = new Color(0f, 0f, 0f, 0.12f);
            vpImg.raycastTarget = true;
            viewportGo.GetComponent<Mask>().showMaskGraphic = false;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _contentRt = (RectTransform)contentGo.transform;
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.spacing = 2f;
            vlg.padding = new RectOffset(6, 6, 6, 6);
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = _listGo.AddComponent<ScrollRect>();
            scroll.viewport = vpRt;
            scroll.content = _contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            BuildTooltip();
            RebuildRows();
            _listGo.SetActive(false);
            _built = true;
        }

        private void BuildTooltip()
        {
            _tooltipGo = HudUiKit.CreateFramedRect(transform, TooltipName,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-468f, -160f), new Vector2(320f, 200f), HudUiKit.TexBanner);
            _tooltipRt = (RectTransform)_tooltipGo.transform;
            var host = HudUiKit.CreateInsetHost(_tooltipGo.transform, "TipInner", HudUiKit.InsetBanner);
            var col = host.gameObject.AddComponent<VerticalLayoutGroup>();
            col.childAlignment = TextAnchor.UpperLeft;
            col.childControlHeight = true;
            col.childControlWidth = true;
            col.childForceExpandHeight = false;
            col.childForceExpandWidth = true;
            col.spacing = 4f;
            col.padding = new RectOffset(8, 8, 6, 6);
            _tooltipTitle = CreateText(host, "TipTitle", "", 16, FontStyle.Bold,
                new Color(1f, 0.90f, 0.56f), TextAnchor.UpperLeft);
            _tooltipBody = CreateText(host, "TipBody", "", 13, FontStyle.Normal,
                new Color(0.92f, 0.95f, 0.98f), TextAnchor.UpperLeft);
            _tooltipBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipHint = CreateText(host, "TipHint", "", 11, FontStyle.Italic,
                new Color(0.62f, 0.88f, 1f), TextAnchor.UpperLeft);
            var cg = _tooltipGo.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            _tooltipGo.SetActive(false);
        }

        public void RebuildRows()
        {
            for (int i = 0; i < _rowGos.Count; i++)
                if (_rowGos[i] != null)
                {
                    if (Application.isPlaying) Destroy(_rowGos[i]);
                    else DestroyImmediate(_rowGos[i]);
                }
            _rowGos.Clear();
            _keycapTexts.Clear();
            _rowHighlights.Clear();
            _rows.Clear();
            _rows.AddRange(HudShortcutsMenuModel.BuildRows());
            if (_contentRt == null) return;

            for (int i = 0; i < _rows.Count; i++)
            {
                int idx = i;
                var row = _rows[i];
                if (row.IsGroupHeader)
                {
                    var header = new GameObject("Group_" + row.Group, typeof(RectTransform), typeof(LayoutElement));
                    header.transform.SetParent(_contentRt, false);
                    header.GetComponent<LayoutElement>().preferredHeight = 26f;
                    header.GetComponent<LayoutElement>().minHeight = 26f;
                    CreateText(header.transform, "Grp", row.Group.ToUpperInvariant(), 12, FontStyle.Bold,
                        new Color(0.98f, 0.82f, 0.40f), TextAnchor.MiddleLeft);
                    _rowGos.Add(header);
                    _keycapTexts.Add(null);
                    _rowHighlights.Add(null);
                    continue;
                }

                var rowGo = new GameObject("Row_" + row.Action, typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Button));
                rowGo.transform.SetParent(_contentRt, false);
                var le = rowGo.GetComponent<LayoutElement>();
                le.preferredHeight = 36f;
                le.minHeight = 36f;
                var hl = rowGo.GetComponent<Image>();
                hl.sprite = HudUiKit.WhiteSprite;
                hl.color = new Color(1f, 1f, 1f, 0.04f);
                hl.raycastTarget = true;
                var btn = rowGo.GetComponent<Button>();
                btn.targetGraphic = hl;
                btn.onClick.AddListener(() => OnRowClicked(idx));

                var ev = rowGo.AddComponent<HudShortcutsRowPointer>();
                ev.Index = idx;
                ev.Owner = this;

                var keyFrame = HudUiKit.CreateFramedRect(rowGo.transform, "Keycap",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(58f, 30f), HudUiKit.TexCardSlot);
                var keyHost = HudUiKit.CreateInsetHost(keyFrame.transform, "Cap", HudUiKit.InsetCardSlot);
                var cap = CreateText(keyHost, "CapTxt", row.Keycap, 12, FontStyle.Bold,
                    new Color(1f, 0.95f, 0.75f), TextAnchor.MiddleCenter);

                var label = CreateText(rowGo.transform, "Name", row.Label, 14, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft);
                var lrt = (RectTransform)label.transform;
                lrt.anchorMin = new Vector2(0f, 0f);
                lrt.anchorMax = new Vector2(1f, 1f);
                lrt.offsetMin = new Vector2(74f, 0f);
                lrt.offsetMax = new Vector2(-8f, 0f);

                _rowGos.Add(rowGo);
                _keycapTexts.Add(cap);
                _rowHighlights.Add(hl);
            }
        }

        internal void OnRowHover(int index)
        {
            HighlightRow(index);
        }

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

        private GameplayShortcutHost ResolveHostFallback()
        {
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null) return boot.BuildShortcutHost();
            var khar = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (khar != null) return khar.BuildShortcutHost();
            var ship = FindFirstObjectByType<MotherShipInteriorRuntimeController>();
            if (ship != null) return ship.BuildShortcutHost();
            return null;
        }

        private void HandleGamepadNavigation()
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
                return;
            }
            if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame))
                OnRowClicked(_highlight);
        }

        private void ApplyHighlight()
        {
            for (int i = 0; i < _rowHighlights.Count; i++)
            {
                if (_rowHighlights[i] == null) continue;
                bool on = i == _highlight;
                _rowHighlights[i].color = on
                    ? new Color(1f, 0.82f, 0.32f, 0.28f)
                    : new Color(1f, 1f, 1f, 0.04f);
            }
            if (_highlight >= 0 && _highlight < _rowGos.Count && _rowGos[_highlight] != null && _contentRt != null)
            {
                var rowRt = (RectTransform)_rowGos[_highlight].transform;
                float y = -rowRt.anchoredPosition.y;
                // Mantém a linha visível no scroll, aproximado.
                var scroll = _listGo != null ? _listGo.GetComponent<ScrollRect>() : null;
                if (scroll != null)
                    scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((_highlight + 1f) / Mathf.Max(1f, _rows.Count));
            }
        }

        private void ShowTooltipFor(int index)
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
            // Ao lado esquerdo da lista, alinhado à linha destacada.
            float y = -84f - 36f * Mathf.Max(0, index) * 0.35f;
            y = Mathf.Clamp(y, -620f, -84f);
            if (_tooltipRt != null)
                _tooltipRt.anchoredPosition = new Vector2(-468f, y);
        }

        private void HideTooltip()
        {
            if (_tooltipGo != null) _tooltipGo.SetActive(false);
        }

        private Text CreateText(Transform parent, string name, string content, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = _font;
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
