using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cartão ornamentado de missões (abaixo do minimapa): missão principal, secundárias e
    /// coletas, com recolher/expandir e estado vazio. Usa frame_deity_gold — a mesma família
    /// do cartão de identidade. Sem caixas planas e sem arte gerada.
    /// </summary>
    public sealed class HudQuestTrackerCard : MonoBehaviour
    {
        public const float DefaultWidth = 300f;
        public const float CollapsedHeight = 56f;
        public const float ExpandedMinHeight = 160f;
        public const float ExpandedMaxHeight = 448f;
        public const float TopOffset = InventorySidebarLayout.QuestCardTopOffset;

        private Font _font;
        private RectTransform _rt;
        private RectTransform _bodyRt;
        private RectTransform _listRt;
        private Text _headerTitle;
        private Text _chevron;
        private Text _emptyText;
        private Text _mainTitleMirror;
        private readonly List<RowUi> _rows = new List<RowUi>(8);
        private bool _expanded = true;
        private Action _onOpenJournal;

        private sealed class RowUi
        {
            public GameObject Root;
            public Image Accent;
            public Outline AccentGlow;
            public Text Icon;
            public Text Title;
            public Text Objective;
            public Text Progress;
        }

        public GameObject Root => gameObject;
        public RectTransform Rect => _rt;
        public bool IsExpanded => _expanded;
        public string DisplayedTitle => _headerTitle != null ? _headerTitle.text : "";
        public string DisplayedMainTitle => _mainTitleMirror != null ? _mainTitleMirror.text : "";
        public int VisibleRowCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _rows.Count; i++)
                    if (_rows[i].Root != null && _rows[i].Root.activeSelf) n++;
                return n;
            }
        }

        public static HudQuestTrackerCard Build(Transform canvasRoot, Font font, Action onOpenJournal = null)
        {
            var go = new GameObject("AionQuestTrackerPanel", typeof(RectTransform), typeof(HudQuestTrackerCard));
            go.transform.SetParent(canvasRoot, false);
            var card = go.GetComponent<HudQuestTrackerCard>();
            card.Initialize(font, onOpenJournal);
            return card;
        }

        public void Initialize(Font font, Action onOpenJournal)
        {
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _onOpenJournal = onOpenJournal;
            _rt = (RectTransform)transform;
            _rt.anchorMin = _rt.anchorMax = _rt.pivot = new Vector2(1f, 1f);
            _rt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -TopOffset);
            _rt.sizeDelta = new Vector2(DefaultWidth, ExpandedMinHeight);

            HudUiKit.AddFrame(transform, HudUiKit.TexDeityGold);

            var header = CreateStretch("Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            var headerRt = (RectTransform)header.transform;
            headerRt.sizeDelta = new Vector2(0f, 36f);
            headerRt.anchoredPosition = Vector2.zero;

            _headerTitle = CreateLabel(header.transform, "HeaderTitle", "CRÔNICAS DE ANU", 12, FontStyle.Bold,
                HudQuestChrome.HeaderText, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(-40f, 0f));

            _chevron = CreateLabel(header.transform, "Chevron", "▾", 16, FontStyle.Bold,
                HudQuestChrome.HeaderText, TextAnchor.MiddleRight,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-36f, 0f), new Vector2(14f, 0f));
            var chevronRt = (RectTransform)_chevron.transform;
            chevronRt.sizeDelta = new Vector2(28f, 28f);

            var headerBtn = header.AddComponent<Button>();
            var headerHit = header.AddComponent<Image>();
            headerHit.color = new Color(0f, 0f, 0f, 0f);
            headerHit.raycastTarget = true;
            headerBtn.targetGraphic = headerHit;
            headerBtn.onClick.AddListener(ToggleExpanded);

            var journalBtnGo = new GameObject("JournalBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            journalBtnGo.transform.SetParent(header.transform, false);
            var jrt = (RectTransform)journalBtnGo.transform;
            jrt.anchorMin = new Vector2(1f, 0.5f);
            jrt.anchorMax = new Vector2(1f, 0.5f);
            jrt.pivot = new Vector2(1f, 0.5f);
            jrt.anchoredPosition = new Vector2(-8f, 0f);
            jrt.sizeDelta = new Vector2(22f, 22f);
            var jimg = journalBtnGo.GetComponent<Image>();
            jimg.color = new Color(0f, 0f, 0f, 0f);
            jimg.raycastTarget = true;
            CreateLabel(journalBtnGo.transform, "JLbl", "☰", 13, FontStyle.Bold, HudQuestChrome.HeaderText,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            journalBtnGo.GetComponent<Button>().onClick.AddListener(() => _onOpenJournal?.Invoke());

            _bodyRt = (RectTransform)CreateStretch("Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f)).transform;
            // frame_deity_gold é opaco: o texto precisa ficar na lâmina interna, com folga
            // para a fileira dourada (~8–12 px) e para o Mask do ScrollRect não comer o início.
            _bodyRt.offsetMin = new Vector2(22f, 16f);
            _bodyRt.offsetMax = new Vector2(-22f, -40f);

            var scrollGo = new GameObject("ListScroll", typeof(RectTransform), typeof(Image), typeof(Mask));
            scrollGo.transform.SetParent(_bodyRt, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var maskImg = scrollGo.GetComponent<Image>();
            maskImg.color = new Color(1f, 1f, 1f, 0.02f);
            maskImg.raycastTarget = true;
            scrollGo.GetComponent<Mask>().showMaskGraphic = false;
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            listGo.transform.SetParent(scrollGo.transform, false);
            _listRt = (RectTransform)listGo.transform;
            _listRt.anchorMin = new Vector2(0f, 1f);
            _listRt.anchorMax = new Vector2(1f, 1f);
            _listRt.pivot = new Vector2(0f, 1f);
            _listRt.anchoredPosition = Vector2.zero;
            _listRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = listGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.padding = new RectOffset(2, 2, 0, 2);
            var fit = listGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = _listRt;
            scroll.viewport = srt;

            _emptyText = CreateLabel(_bodyRt, "EmptyState", "Nenhuma missão ativa.", 12, FontStyle.Italic,
                HudQuestChrome.MutedText, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _emptyText.gameObject.SetActive(false);

            for (int i = 0; i < 8; i++)
                _rows.Add(BuildRow(_listRt));
        }

        public void ToggleExpanded()
        {
            SetExpanded(!_expanded);
        }

        public void SetExpanded(bool expanded)
        {
            _expanded = expanded;
            if (_chevron != null) _chevron.text = _expanded ? "▾" : "▸";
            if (_bodyRt != null) _bodyRt.gameObject.SetActive(_expanded);
            ApplyHeight(_lastBodyHeight);
        }

        private float _lastBodyHeight = 120f;

        public void Refresh(GameSession session)
        {
            var entries = HudQuestTrackerModel.Build(session);
            bool any = entries.Count > 0;
            if (_emptyText != null) _emptyText.gameObject.SetActive(_expanded && !any);
            if (_listRt != null) _listRt.gameObject.SetActive(any);

            if (any)
            {
                var main = entries[0];
                if (_headerTitle != null)
                    _headerTitle.text = "CRÔNICAS DE ANU";
                if (_mainTitleMirror == null && _rows.Count > 0)
                    _mainTitleMirror = _rows[0].Title;
            }
            else if (_headerTitle != null)
                _headerTitle.text = "CRÔNICAS DE ANU";

            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= entries.Count)
                {
                    _rows[i].Root.SetActive(false);
                    continue;
                }
                BindRow(_rows[i], entries[i]);
            }

            Canvas.ForceUpdateCanvases();
            LockListWidth();
            Canvas.ForceUpdateCanvases();
            FitRowsToFullTitles();
            Canvas.ForceUpdateCanvases();
            float body = 0f;
            if (any && _listRt != null)
                body = Mathf.Clamp(_listRt.rect.height > 1f ? _listRt.rect.height : entries.Count * 72f, 80f, ExpandedMaxHeight - 48f);
            _lastBodyHeight = body;
            ApplyHeight(body);
            LockListWidth();
            FitRowsToFullTitles();
        }

        public void ApplyRightInset()
        {
            if (_rt == null) return;
            _rt.anchoredPosition = new Vector2(-12f - HudSafeArea.RightInset, -TopOffset);
        }

        private void ApplyHeight(float bodyHeight)
        {
            if (_rt == null) return;
            float h = _expanded
                ? Mathf.Clamp(bodyHeight + 54f, ExpandedMinHeight, ExpandedMaxHeight)
                : CollapsedHeight;
            _rt.sizeDelta = new Vector2(DefaultWidth, h);
        }

        private RowUi BuildRow(Transform parent)
        {
            var go = new GameObject("QuestRow", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = 60f;
            le.preferredHeight = 68f;
            le.flexibleWidth = 1f;

            var accent = new GameObject("Accent", typeof(RectTransform), typeof(Image), typeof(Outline));
            accent.transform.SetParent(go.transform, false);
            var art = (RectTransform)accent.transform;
            art.anchorMin = new Vector2(0f, 0.12f);
            art.anchorMax = new Vector2(0f, 0.88f);
            art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = Vector2.zero;
            art.sizeDelta = new Vector2(3f, 0f);
            var accentImg = accent.GetComponent<Image>();
            accentImg.raycastTarget = false;
            var glow = accent.GetComponent<Outline>();
            glow.effectDistance = new Vector2(1.4f, 0f);

            var icon = CreateLabel(go.transform, "Icon", "◆", 13, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperLeft,
                new Vector2(0f, 0.52f), new Vector2(0f, 1f), new Vector2(10f, -2f), new Vector2(-28f, 0f));
            var iconRt = (RectTransform)icon.transform;
            iconRt.sizeDelta = new Vector2(18f, 18f);
            iconRt.anchorMin = new Vector2(0f, 1f);
            iconRt.anchorMax = new Vector2(0f, 1f);
            iconRt.pivot = new Vector2(0f, 1f);
            iconRt.anchoredPosition = new Vector2(10f, -2f);
            iconRt.sizeDelta = new Vector2(18f, 18f);

            var title = CreateLabel(go.transform, "Title", "", 12, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -40f), new Vector2(-52f, -2f));
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            var titleRt = (RectTransform)title.transform;
            titleRt.pivot = new Vector2(0f, 1f);

            var obj = CreateLabel(go.transform, "Objective", "", 10, FontStyle.Normal, HudQuestChrome.BodyText, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -70f), new Vector2(-4f, -42f));
            obj.horizontalOverflow = HorizontalWrapMode.Wrap;
            obj.verticalOverflow = VerticalWrapMode.Overflow;
            var objRt = (RectTransform)obj.transform;
            objRt.pivot = new Vector2(0f, 1f);

            var prog = CreateLabel(go.transform, "Progress", "", 11, FontStyle.Bold, HudQuestChrome.MainTitle, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, -16f), new Vector2(-2f, -1f));
            var prt = (RectTransform)prog.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(1f, 1f);
            prt.anchoredPosition = new Vector2(-2f, -2f);
            prt.sizeDelta = new Vector2(50f, 16f);

            go.SetActive(false);
            return new RowUi
            {
                Root = go, Accent = accentImg, AccentGlow = glow, Icon = icon, Title = title, Objective = obj, Progress = prog
            };
        }

        private static void BindRow(RowUi row, HudQuestEntry entry)
        {
            row.Root.SetActive(true);
            var titleCol = HudQuestChrome.Title(entry.Kind);
            var accent = HudQuestChrome.Accent(entry.Kind);
            var glow = HudQuestChrome.Glow(entry.Kind);
            row.Accent.color = accent;
            row.AccentGlow.effectColor = glow;
            row.Icon.text = HudQuestChrome.Icon(entry.Kind);
            row.Icon.color = titleCol;
            ApplySoftGlow(row.Icon.gameObject, glow);
            row.Title.text = entry.Title ?? "";
            row.Title.color = titleCol;
            ApplySoftGlow(row.Title.gameObject, glow);
            row.Objective.text = entry.Objective ?? "";
            row.Objective.color = HudQuestChrome.BodyText;
            row.Progress.text = entry.ProgressLabel;
            row.Progress.color = titleCol;
            row.Progress.gameObject.SetActive(entry.HasProgress);

            // A altura final é calculada em FitRowsToFullTitles: o título nunca trunca.
        }

        private static void ApplySoftGlow(GameObject go, Color glow)
        {
            var outline = go.GetComponent<Outline>();
            if (outline == null) outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(glow.r, glow.g, glow.b, Mathf.Min(0.45f, glow.a + 0.08f));
            outline.effectDistance = new Vector2(0.8f, -0.8f);
        }

        private void FitRowsToFullTitles()
        {
            if (_listRt == null) return;
            float listW = _listRt.rect.width;
            if (listW < 8f) listW = DefaultWidth - 48f;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row == null || row.Root == null || !row.Root.activeSelf) continue;
                var titleRt = (RectTransform)row.Title.transform;
                var objRt = (RectTransform)row.Objective.transform;
                // Largura real do título (folha esquerda 28, calha do progresso 52).
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.offsetMin = new Vector2(28f, titleRt.offsetMin.y);
                titleRt.offsetMax = new Vector2(-52f, -2f);
                float titleH = Mathf.Max(16f, row.Title.preferredHeight);
                titleRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleH);

                objRt.anchorMin = new Vector2(0f, 1f);
                objRt.anchorMax = new Vector2(1f, 1f);
                objRt.pivot = new Vector2(0f, 1f);
                objRt.offsetMin = new Vector2(28f, objRt.offsetMin.y);
                objRt.offsetMax = new Vector2(-4f, -(2f + titleH + 4f));
                float objH = string.IsNullOrEmpty(row.Objective.text) ? 0f : Mathf.Max(12f, row.Objective.preferredHeight);
                objRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, objH);

                var le = row.Root.GetComponent<LayoutElement>();
                if (le != null)
                {
                    float h = 2f + titleH + (objH > 0f ? 4f + objH : 0f) + 6f;
                    le.minHeight = h;
                    le.preferredHeight = h;
                    le.flexibleHeight = 0f;
                }
            }
        }

        private void LockListWidth()
        {
            if (_listRt == null) return;
            _listRt.anchorMin = new Vector2(0f, 1f);
            _listRt.anchorMax = new Vector2(1f, 1f);
            _listRt.pivot = new Vector2(0f, 1f);
            float h = _listRt.sizeDelta.y;
            _listRt.anchoredPosition = Vector2.zero;
            _listRt.sizeDelta = new Vector2(0f, h);
            _listRt.offsetMin = new Vector2(0f, _listRt.offsetMin.y);
            _listRt.offsetMax = new Vector2(0f, _listRt.offsetMax.y);
        }

        private GameObject CreateStretch(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color col,
            TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }
    }
}
