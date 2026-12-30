using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Modal do combate (clique num slot vazio ou botão direito num slot da barra): grade responsiva com TODAS as
    /// habilidades desbloqueadas (arte grande 112 px com moldura de tier, nome, nível, MP, recarga, elemento, selo
    /// "no slot N"/"ATUAL", brilho no hover). Clicar numa substitui a do slot; se ela já estava em outro slot, as duas
    /// trocam de lugar. Esc, clique fora ou CANCELAR fecham sem mudar nada. A moldura e as placas são geradas por código
    /// (<see cref="PdProceduralUiSprites"/>). Segura o input do mundo (PartyUiInputGate) enquanto está aberto.
    /// </summary>
    public sealed class SkillHotbarPickerModal : MonoBehaviour
    {
        public const string GateOwner = "hotbar-picker";
        private const float OpenSeconds = 0.14f;

        public const float IconSize = 112f;
        public const float CellHeight = 144f;
        public const float CellMinWidth = 340f;
        private const float CellGap = 12f;
        private const float HeaderH = 112f;
        private const float FooterH = 78f;
        private const float FramePad = 30f;

        private static readonly Color Gold = new Color(0.965f, 0.886f, 0.627f);
        private static readonly Color GoldHi = new Color(1f, 0.84f, 0.42f);
        private static readonly Color Cyan = new Color(0.45f, 0.86f, 1f);
        private static readonly Color Emerald = new Color(0.43f, 0.91f, 0.72f);

        private static SkillHotbarPickerModal _current;
        public static bool IsOpen => _current != null;

        private GameSession _session;
        private CombatUnitState _unit;
        private int _slot;
        private Font _font;
        private CanvasGroup _group;
        private RectTransform _card;
        private RectTransform _listView;
        private RectTransform _content;
        private GridLayoutGroup _grid;
        private ScrollRect _scroll;
        private int _skillCount;
        private Vector2 _lastRootSize;
        private float _t;
        private bool _closing;
        private Action _onChanged;

        public static SkillHotbarPickerModal Open(Transform canvasRoot, Font font, GameSession session,
            CombatUnitState unit, int slotIndex, Action onChanged = null)
        {
            if (canvasRoot == null || session == null || unit == null) return null;
            if (_current != null) _current.CloseImmediate();

            var go = new GameObject("SkillHotbarPickerModal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(SkillHotbarPickerModal));
            go.transform.SetParent(canvasRoot, false);
            go.transform.SetAsLastSibling();
            var m = go.GetComponent<SkillHotbarPickerModal>();
            m._session = session;
            m._unit = unit;
            m._slot = Mathf.Clamp(slotIndex, 0, SkillHotbarBindings.SlotCount - 1);
            m._font = font ?? PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            m._onChanged = onChanged;
            m.Build();
            _current = m;
            PartyUiInputGate.Set(GateOwner, true);
            return m;
        }

        public static void CloseCurrent()
        {
            if (_current != null) _current.Close();
        }

        private static string L(string key, params object[] args)
        {
            string fmt = LocalizationCatalog.Get(key, LocalizationCatalog.ActiveLanguage);
            return args == null || args.Length == 0 ? fmt : string.Format(fmt, args);
        }

        /// <summary>Tier visual da habilidade (pelo nível exigido): 0 comum, 1 raro, 2 épico, 3 lendário.</summary>
        public static int TierOf(ClassSkillBarSlotData d)
        {
            int lv = d != null ? d.RequiredLevel : 1;
            if (lv >= 30) return 3;
            if (lv >= 15) return 2;
            if (lv >= 5) return 1;
            return 0;
        }

        public static Color TierColor(int tier)
        {
            switch (tier)
            {
                case 3: return new Color(1f, 0.62f, 0.18f);
                case 2: return new Color(0.78f, 0.45f, 1f);
                case 1: return new Color(0.35f, 0.72f, 1f);
                default: return new Color(0.70f, 0.78f, 0.88f);
            }
        }

        /// <summary>Colunas da grade para a largura útil do viewport (puro; testável).</summary>
        public static int ColumnsFor(float viewWidth)
        {
            return Mathf.Max(1, Mathf.FloorToInt((viewWidth + CellGap) / (CellMinWidth + CellGap)));
        }

        // ------------------------------------------------------------------------------------ build
        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var bg = GetComponent<Image>();
            bg.color = new Color(0.008f, 0.014f, 0.035f, 0.74f);
            bg.raycastTarget = true; // engole cliques: o mundo e a barra não recebem nada por baixo
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;

            var outside = gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.targetGraphic = bg;
            outside.onClick.AddListener(Close);

            var unlocked = _session.GetUnlockedHotbarSkills(_unit);
            _skillCount = unlocked.Count;
            string currentId = SkillHotbarBindings.GetBoundId(_unit, _slot);

            // card + halo + moldura
            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(transform, false);
            _card = (RectTransform)cardGo.transform;
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            var cardImg = cardGo.GetComponent<Image>();
            cardImg.color = new Color(0f, 0f, 0f, 0.001f);
            cardImg.raycastTarget = true; // clique no card não fecha
            var absorb = cardGo.GetComponent<Button>();
            absorb.transition = Selectable.Transition.None;
            absorb.targetGraphic = cardImg;

            var halo = Stretch(NewImage(_card, "Halo", PdProceduralUiSprites.SoftGlow, new Color(0.25f, 0.6f, 1f, 0.30f)), -12f);
            halo.raycastTarget = false;
            var frame = Stretch(NewImage(_card, "Frame", PdProceduralUiSprites.OrnateFrame, Color.white), 0f);
            frame.raycastTarget = false;
            var sheen = NewImage(_card, "Sheen", PdProceduralUiSprites.TopSheen, new Color(0.35f, 0.62f, 1f, 0.12f));
            sheen.raycastTarget = false;
            var srt = sheen.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.45f); srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(14f, 0f); srt.offsetMax = new Vector2(-14f, -14f);

            BuildHeader(_card);
            BuildList(_card, unlocked, currentId);
            BuildFooter(_card, !string.IsNullOrEmpty(currentId));

            Relayout(true);
        }

        private void BuildHeader(RectTransform card)
        {
            // gema do slot (losango com o número)
            var gem = NewImage(card, "SlotGem", PdProceduralUiSprites.PlateFill, new Color(0.10f, 0.32f, 0.52f, 1f));
            var gemRt = gem.rectTransform;
            gemRt.anchorMin = gemRt.anchorMax = new Vector2(0f, 1f);
            gemRt.pivot = new Vector2(0f, 1f);
            gemRt.anchoredPosition = new Vector2(FramePad + 6f, -26f);
            gemRt.sizeDelta = new Vector2(52f, 52f);
            gem.raycastTarget = false;
            var gemBorder = Stretch(NewImage(gemRt, "Border", PdProceduralUiSprites.PlateBorderSprite, GoldHi), 0f);
            gemBorder.raycastTarget = false;
            var num = Label(gemRt, (_slot + 1).ToString(), 26, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
            Fill((RectTransform)num.transform);

            var title = Label(card, L("hotbar.picker.title", _slot + 1), 24, FontStyle.Bold, GoldHi, TextAnchor.MiddleLeft);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var trt = (RectTransform)title.transform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(FramePad + 72f, -24f);
            trt.sizeDelta = new Vector2(-(FramePad * 2f + 72f + 150f), 32f);

            var hint = Label(card, L("hotbar.picker.hint"), 13, FontStyle.Normal, new Color(0.62f, 0.80f, 0.97f), TextAnchor.UpperLeft);
            var hrt = (RectTransform)hint.transform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(FramePad + 72f, -58f);
            hrt.sizeDelta = new Vector2(-(FramePad * 2f + 72f), 20f);

            // contador (canto superior direito)
            var count = NewImage(card, "Count", PdProceduralUiSprites.PlateFill, new Color(0.05f, 0.11f, 0.21f, 1f));
            count.raycastTarget = false; count.pixelsPerUnitMultiplier = 2.5f;
            var crt = count.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-FramePad - 6f, -30f); crt.sizeDelta = new Vector2(132f, 30f);
            Stretch(NewImage(crt, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(0.35f, 0.76f, 0.93f, 0.8f)), 0f).raycastTarget = false;
            var ct = Label(crt, L("hotbar.picker.count", _skillCount), 12, FontStyle.Bold, Cyan, TextAnchor.MiddleCenter);
            Fill((RectTransform)ct.transform);

            // divisor dourado com losango central
            var line = NewImage(card, "Divider", PdProceduralUiSprites.FadeLine, new Color(0.9f, 0.74f, 0.32f, 0.95f));
            line.raycastTarget = false;
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(1f, 1f); lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -(HeaderH - 12f)); lrt.sizeDelta = new Vector2(-(FramePad * 2f), 4f);
            var dia = NewImage(card, "DividerGem", PdProceduralUiSprites.PlateFill, Cyan);
            dia.raycastTarget = false; dia.pixelsPerUnitMultiplier = 4f;
            var drt = dia.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 1f); drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(0f, -(HeaderH - 10f)); drt.sizeDelta = new Vector2(10f, 10f);
            drt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private void BuildList(RectTransform card, List<ClassSkillBarSlotData> unlocked, string currentId)
        {
            var viewGo = new GameObject("List", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewGo.transform.SetParent(card, false);
            _listView = (RectTransform)viewGo.transform;
            _listView.anchorMin = Vector2.zero; _listView.anchorMax = Vector2.one;
            _listView.offsetMin = new Vector2(FramePad, FooterH);
            _listView.offsetMax = new Vector2(-FramePad - 16f, -HeaderH);
            viewGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

            var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewGo.transform, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = new Vector2(1f, 1f); _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero; _content.sizeDelta = Vector2.zero;
            _grid = content.GetComponent<GridLayoutGroup>();
            _grid.spacing = new Vector2(CellGap, CellGap);
            _grid.cellSize = new Vector2(CellMinWidth, CellHeight);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = 1;
            _grid.childAlignment = TextAnchor.UpperLeft;
            _grid.padding = new RectOffset(0, 0, 6, 10);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // barra de rolagem estilizada, dentro da moldura
            var sbGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(card, false);
            var sbRt = (RectTransform)sbGo.transform;
            sbRt.anchorMin = new Vector2(1f, 0f); sbRt.anchorMax = new Vector2(1f, 1f); sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-FramePad - 10f, FooterH + 8f); sbRt.offsetMax = new Vector2(-FramePad, -HeaderH - 8f);
            var track = sbGo.GetComponent<Image>();
            track.sprite = PdProceduralUiSprites.PlateFill; track.type = Image.Type.Sliced;
            track.color = new Color(0.02f, 0.05f, 0.11f, 0.9f); track.pixelsPerUnitMultiplier = 4f;
            var area = new GameObject("Area", typeof(RectTransform));
            area.transform.SetParent(sbGo.transform, false);
            Fill((RectTransform)area.transform);
            var handle = NewImage((RectTransform)area.transform, "Handle", PdProceduralUiSprites.PlateFill, new Color(0.86f, 0.70f, 0.30f, 0.9f)); handle.pixelsPerUnitMultiplier = 4f;
            Fill(handle.rectTransform);
            var sb = sbGo.GetComponent<Scrollbar>();
            sb.handleRect = handle.rectTransform; sb.targetGraphic = handle;
            sb.direction = Scrollbar.Direction.BottomToTop;
            var sbc = sb.colors;
            sbc.highlightedColor = new Color(1.15f, 1.1f, 1f, 1f); sbc.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            sb.colors = sbc;

            _scroll = viewGo.GetComponent<ScrollRect>();
            _scroll.viewport = _listView; _scroll.content = _content;
            _scroll.horizontal = false; _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 34f;
            _scroll.verticalScrollbar = sb;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            if (unlocked.Count == 0)
            {
                var none = Label(_listView, L("hotbar.picker.none"), 16, FontStyle.Italic, new Color(0.7f, 0.78f, 0.9f), TextAnchor.MiddleCenter);
                Fill((RectTransform)none.transform);
                return;
            }
            for (int i = 0; i < unlocked.Count; i++)
                BuildCell(_content, unlocked[i], string.Equals(unlocked[i].SkillId, currentId, StringComparison.OrdinalIgnoreCase));
        }

        private void BuildCell(Transform parent, ClassSkillBarSlotData d, bool isCurrent)
        {
            int tier = TierOf(d);
            Color tc = TierColor(tier);
            var go = new GameObject("Cell_" + d.SkillId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(SkillPickerCellHover));
            go.transform.SetParent(parent, false);
            var cellRt = (RectTransform)go.transform;
            var hit = go.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            string id = d.SkillId;
            btn.onClick.AddListener(() =>
            {
                if (!IsUnitStillActive()) { Close(); return; }
                var res = _session.AssignHotbarSlot(_slot, id, _unit);
                if (res.Ok) Changed();
                Close();
            });

            var glow = Stretch(NewImage(cellRt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(tc.r, tc.g, tc.b, 0f)), -8f);
            glow.raycastTarget = false;
            var fill = Stretch(NewImage(cellRt, "Fill", PdProceduralUiSprites.PlateFill,
                isCurrent ? new Color(0.07f, 0.20f, 0.17f, 0.96f) : new Color(0.055f, 0.095f, 0.19f, 0.96f)), 0f);
            fill.raycastTarget = false;
            var border = Stretch(NewImage(cellRt, "Border", PdProceduralUiSprites.PlateBorderSprite,
                isCurrent ? new Color(Emerald.r, Emerald.g, Emerald.b, 0.85f) : new Color(0.38f, 0.52f, 0.72f, 0.55f)), 0f);
            border.raycastTarget = false;

            // ícone grande com moldura de tier
            var iconHost = new GameObject("IconHost", typeof(RectTransform));
            iconHost.transform.SetParent(cellRt, false);
            var ih = (RectTransform)iconHost.transform;
            ih.anchorMin = ih.anchorMax = new Vector2(0f, 0.5f); ih.pivot = new Vector2(0f, 0.5f);
            ih.anchoredPosition = new Vector2(14f, 0f); ih.sizeDelta = new Vector2(IconSize, IconSize);
            var iconBack = Stretch(NewImage(ih, "Back", PdProceduralUiSprites.PlateFill, new Color(0.02f, 0.03f, 0.07f, 1f)), 0f);
            iconBack.raycastTarget = false;
            var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            icoGo.transform.SetParent(ih, false);
            var irt = (RectTransform)icoGo.transform;
            Fill(irt, 5f);
            var ico = icoGo.GetComponent<RawImage>();
            ico.texture = CombatSkillIconResolver.Resolve(d.IconKey, d.OwnerClassId);
            ico.color = ico.texture != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            ico.raycastTarget = false;
            var tierFrame = Stretch(NewImage(ih, "TierFrame", PdProceduralUiSprites.PlateBorderSprite, tc), 0f);
            tierFrame.raycastTarget = false;

            // selo "ATUAL" / "no slot N" sobre a base do ícone
            string tag = isCurrent ? L("hotbar.picker.current") : (d.SlotIndex >= 0 ? L("hotbar.picker.in_slot", d.SlotIndex + 1) : "");
            if (tag.Length > 0)
            {
                var badge = NewImage(ih, "Badge", PdProceduralUiSprites.PlateFill,
                    isCurrent ? new Color(0.05f, 0.45f, 0.32f, 0.97f) : new Color(0.12f, 0.17f, 0.30f, 0.97f));
                badge.raycastTarget = false; badge.pixelsPerUnitMultiplier = 3f;
                var brt = badge.rectTransform;
                brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 0f); brt.pivot = new Vector2(0.5f, 0f);
                brt.anchoredPosition = new Vector2(0f, 4f); brt.sizeDelta = new Vector2(-8f, 20f);
                Stretch(NewImage(brt, "B", PdProceduralUiSprites.PlateBorderSprite, isCurrent ? Emerald : new Color(0.7f, 0.78f, 0.92f, 0.8f)), 0f).raycastTarget = false;
                var bt = Label(brt, tag.ToUpperInvariant(), 11, FontStyle.Bold, isCurrent ? Emerald : new Color(0.85f, 0.9f, 1f), TextAnchor.MiddleCenter);
                Fill((RectTransform)bt.transform);
            }

            // coluna de texto
            var colGo = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(RectMask2D));
            colGo.transform.SetParent(cellRt, false);
            var col = (RectTransform)colGo.transform;
            col.anchorMin = Vector2.zero; col.anchorMax = Vector2.one;
            col.offsetMin = new Vector2(14f + IconSize + 14f, 10f); col.offsetMax = new Vector2(-14f, -10f);
            var vlg = colGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f; vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.childAlignment = TextAnchor.UpperLeft;

            bool en = LocalizationCatalog.IsEnglishActive;
            string name = en ? LocalizationCatalog.TranslateText(d.DisplayName) : d.DisplayName;
            var nameTxt = Label(col, name, 17, FontStyle.Bold, new Color(1f, 0.92f, 0.62f), TextAnchor.UpperLeft);
            nameTxt.verticalOverflow = VerticalWrapMode.Truncate;
            var nle = nameTxt.gameObject.AddComponent<LayoutElement>(); nle.preferredHeight = 22f; nle.minHeight = 22f;

            var row1 = ChipRow(col);
            Chip(row1, L("hotbar.picker.lvl", d.RequiredLevel), new Color(0.10f, 0.24f, 0.42f), Cyan);
            int effMpCost = _unit != null && d.MpCost > 0
                ? AetherChroniclesCatalog.ComputePassiveEffectiveMpCost(_unit, d.MpCost)
                : d.MpCost;
            string cost = d.TpCost > 0 ? d.TpCost + " TP" : (effMpCost > 0 ? effMpCost + " MP" : L("hotbar.picker.nocost"));
            Chip(row1, cost, new Color(0.10f, 0.20f, 0.48f), new Color(0.62f, 0.78f, 1f));
            string cd = d.CooldownTotalSeconds > 0.01f ? L("hotbar.picker.cd", $"{d.CooldownTotalSeconds:0.#}s") : L("hotbar.picker.cd_none");
            Chip(row1, cd, new Color(0.20f, 0.17f, 0.34f), new Color(0.82f, 0.74f, 1f));

            var row2 = ChipRow(col);
            string el = LocalizeElement(d.Element, LocalizationCatalog.ActiveLanguage);
            Chip(row2, el, ElementTint(d.Element) * 0.35f, Color.Lerp(ElementTint(d.Element), Color.white, 0.35f));
            if (d.IsHeal) Chip(row2, L("hotbar.picker.heal"), new Color(0.07f, 0.28f, 0.20f), Emerald);
            else if (d.IsSelfOrPartyBuff) Chip(row2, L("hotbar.picker.buff"), new Color(0.28f, 0.24f, 0.07f), GoldHi);
            if (d.IsAreaOfEffect) Chip(row2, L("hotbar.picker.aoe"), new Color(0.30f, 0.14f, 0.10f), new Color(1f, 0.72f, 0.55f));

            string desc = SkillPlayerTooltipText.DescribeForHud(d.SkillId, d.Description ?? "", en);
            var descTxt = Label(col, desc, 12, FontStyle.Normal, new Color(0.72f, 0.80f, 0.92f), TextAnchor.UpperLeft);
            descTxt.verticalOverflow = VerticalWrapMode.Truncate;
            var dle = descTxt.gameObject.AddComponent<LayoutElement>(); dle.flexibleHeight = 1f; dle.minHeight = 14f;

            var hover = go.GetComponent<SkillPickerCellHover>();
            hover.Glow = glow; hover.Border = border; hover.Fill = fill; hover.Rect = cellRt;
            hover.TierColor = tc; hover.IsCurrent = isCurrent;
            hover.BorderBase = border.color; hover.FillBase = fill.color; hover.GlowBase = glow.color;
        }

        private static string LocalizeElement(ElementType e, GameLanguage lang)
        {
            if (LocalizationCatalog.IsPortuguese(lang))
                return ElementDisplayNames.Pt(e);

            switch (e)
            {
                case ElementType.Physical:
                    return lang switch
                    {
                        GameLanguage.FR => "Physique",
                        GameLanguage.AL => "Physisch",
                        GameLanguage.CH => "物理",
                        GameLanguage.AR => "جسدي",
                        _ => "Physical"
                    };
                case ElementType.Fire:
                    return lang switch
                    {
                        GameLanguage.FR => "Feu",
                        GameLanguage.AL => "Feuer",
                        GameLanguage.CH => "火焰",
                        GameLanguage.AR => "النار",
                        _ => "Fire"
                    };
                case ElementType.Water:
                    return lang switch
                    {
                        GameLanguage.FR => "Eau",
                        GameLanguage.AL => "Wasser",
                        GameLanguage.CH => "水",
                        GameLanguage.AR => "ماء",
                        _ => "Water"
                    };
                case ElementType.Lightning:
                    return lang switch
                    {
                        GameLanguage.FR => "Foudre",
                        GameLanguage.AL => "Blitz",
                        GameLanguage.CH => "雷电",
                        GameLanguage.AR => "البرق",
                        _ => "Lightning"
                    };
                case ElementType.Cosmic:
                    return lang switch
                    {
                        GameLanguage.FR => "Cosmique",
                        GameLanguage.AL => "Kosmisch",
                        GameLanguage.CH => "宇宙",
                        GameLanguage.AR => "كوني",
                        _ => "Cosmic"
                    };
                case ElementType.Ice:
                    return lang switch
                    {
                        GameLanguage.FR => "Glace",
                        GameLanguage.AL => "Eis",
                        GameLanguage.CH => "寒冰",
                        GameLanguage.AR => "الجليد",
                        _ => "Ice"
                    };
                case ElementType.Earth:
                    return lang switch
                    {
                        GameLanguage.FR => "Terre",
                        GameLanguage.AL => "Erde",
                        GameLanguage.CH => "大地",
                        GameLanguage.AR => "الأرض",
                        _ => "Earth"
                    };
                case ElementType.Wind:
                    return lang switch
                    {
                        GameLanguage.FR => "Vent",
                        GameLanguage.AL => "Wind",
                        GameLanguage.CH => "风",
                        GameLanguage.AR => "رياح",
                        _ => "Wind"
                    };
                case ElementType.Light:
                    return lang switch
                    {
                        GameLanguage.FR => "Lumière",
                        GameLanguage.AL => "Licht",
                        GameLanguage.CH => "光明",
                        GameLanguage.AR => "نور",
                        _ => "Light"
                    };
                case ElementType.Dark:
                    return lang switch
                    {
                        GameLanguage.FR => "Ténèbres",
                        GameLanguage.AL => "Dunkelheit",
                        GameLanguage.CH => "暗影",
                        GameLanguage.AR => "ظلام",
                        _ => "Dark"
                    };
                default:
                    return LocalizationCatalog.TranslateText(ElementDisplayNames.Pt(e), lang);
            }
        }

        private static Color ElementTint(ElementType e)
        {
            switch (e)
            {
                case ElementType.Fire: return new Color(1f, 0.45f, 0.25f);
                case ElementType.Water: return new Color(0.3f, 0.6f, 1f);
                case ElementType.Lightning: return new Color(1f, 0.9f, 0.3f);
                case ElementType.Cosmic: return new Color(0.7f, 0.5f, 1f);
                case ElementType.Ice: return new Color(0.6f, 0.9f, 1f);
                case ElementType.Earth: return new Color(0.7f, 0.55f, 0.3f);
                case ElementType.Wind: return new Color(0.6f, 1f, 0.8f);
                case ElementType.Light: return new Color(1f, 0.96f, 0.7f);
                case ElementType.Dark: return new Color(0.6f, 0.4f, 0.85f);
                default: return new Color(0.78f, 0.82f, 0.9f);
            }
        }

        private RectTransform ChipRow(Transform parent)
        {
            var go = new GameObject("Chips", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 5f; h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleLeft;
            var le = go.GetComponent<LayoutElement>(); le.preferredHeight = 22f; le.minHeight = 22f;
            return (RectTransform)go.transform;
        }

        private void Chip(Transform parent, string text, Color bg, Color fg)
        {
            var go = new GameObject("Chip", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = PdProceduralUiSprites.PlateFill; img.type = Image.Type.Sliced; img.raycastTarget = false;
            img.pixelsPerUnitMultiplier = 3f;
            img.color = new Color(bg.r, bg.g, bg.b, 0.95f);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(8, 8, 2, 2);
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            var t = Label(go.transform, text, 12, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private void BuildFooter(RectTransform card, bool hasCurrent)
        {
            var row = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(card, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 24f); rt.sizeDelta = new Vector2(-FramePad * 2f, 46f);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 16f; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false; h.childControlHeight = false;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;

            if (hasCurrent)
            {
                var clear = StyledButton(rt, L("hotbar.picker.clear"), new Color(0.36f, 0.08f, 0.11f), new Color(0.97f, 0.44f, 0.44f), new Color(1f, 0.72f, 0.68f), 220f);
                clear.onClick.AddListener(() =>
                {
                    if (!IsUnitStillActive()) { Close(); return; }
                    _session.ClearHotbarSlot(_slot, _unit);
                    Changed();
                    Close();
                });
            }
            var cancel = StyledButton(rt, L("hotbar.assign.cancel"), new Color(0.07f, 0.19f, 0.36f), new Color(0.90f, 0.74f, 0.32f), Gold, 240f);
            cancel.onClick.AddListener(Close);
        }

        private Button StyledButton(Transform parent, string text, Color bg, Color border, Color fg, float width)
        {
            var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(SkillPickerCellHover));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, 46f);
            var hit = go.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None; btn.targetGraphic = hit;
            var glow = Stretch(NewImage(rt, "Glow", PdProceduralUiSprites.SoftGlow, new Color(border.r, border.g, border.b, 0f)), -8f);
            glow.raycastTarget = false;
            var fill = Stretch(NewImage(rt, "Fill", PdProceduralUiSprites.PlateFill, bg), 0f);
            fill.raycastTarget = false;
            var bd = Stretch(NewImage(rt, "Border", PdProceduralUiSprites.PlateBorderSprite, new Color(border.r, border.g, border.b, 0.9f)), 0f);
            bd.raycastTarget = false;
            var t = Label(rt, text, 15, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
            Fill((RectTransform)t.transform);
            var hv = go.GetComponent<SkillPickerCellHover>();
            hv.Glow = glow; hv.Border = bd; hv.Fill = fill; hv.Rect = rt; hv.TierColor = border; hv.IsButton = true;
            hv.BorderBase = bd.color; hv.FillBase = fill.color; hv.GlowBase = glow.color;
            return btn;
        }

        // ------------------------------------------------------------------------------------ responsivo
        private void Relayout(bool force)
        {
            var rootRt = (RectTransform)transform;
            Vector2 size = rootRt.rect.size;
            if (!force && (size - _lastRootSize).sqrMagnitude < 0.25f) return;
            _lastRootSize = size;
            if (size.x < 10f || size.y < 10f) size = new Vector2(1280f, 720f);

            float w = Mathf.Clamp(size.x * 0.92f, Mathf.Min(420f, size.x), 1060f);
            float viewW = w - FramePad * 2f - 16f;
            int cols = ColumnsFor(viewW);
            float cellW = Mathf.Floor((viewW - CellGap * (cols - 1)) / cols);
            int count = Mathf.Max(1, _skillCount);
            int rows = Mathf.CeilToInt(count / (float)cols);
            float contentH = rows * CellHeight + (rows - 1) * CellGap + 16f;
            float maxH = Mathf.Max(300f, size.y * 0.90f);
            float h = Mathf.Clamp(HeaderH + FooterH + contentH, Mathf.Min(300f, maxH), Mathf.Min(maxH, 820f));
            _card.sizeDelta = new Vector2(w, h);
            _grid.constraintCount = cols;
            _grid.cellSize = new Vector2(cellW, CellHeight);
        }

        // ------------------------------------------------------------------------------------ ui helpers
        private void Changed() { _onChanged?.Invoke(); }

        private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.type = Image.Type.Sliced; img.color = color;
            return img;
        }

        private static Image Stretch(Image img, float outset)
        {
            Fill(img.rectTransform, -outset);
            return img;
        }

        /// <summary>Estica no pai; inset positivo encolhe.</summary>
        private static void Fill(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        private Text Label(Transform parent, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject("Txt", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.text = text; t.fontSize = size; t.fontStyle = style; t.color = col; t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
            sh.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private bool IsUnitStillActive()
        {
            if (_session == null || _unit == null)
                return false;
            var squad = _session.PlayerSquad;
            if (squad == null || squad.Count == 0)
                return false;
            for (int i = 0; i < squad.Count; i++)
            {
                if (ReferenceEquals(squad[i], _unit))
                    return _unit.IsAlive;
            }
            return false;
        }

        // ------------------------------------------------------------------------------------ ciclo
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_closing)
            {
                _t = Mathf.Max(0f, _t - dt / (OpenSeconds * 0.7f));
                Apply();
                if (_t <= 0f) Destroy(gameObject);
                return;
            }
            if (!IsUnitStillActive())
            {
                Close();
                return;
            }
            _t = Mathf.Min(1f, _t + dt / OpenSeconds);
            Relayout(false);
            Apply();
            if (DesktopInputRouter.WasCloseModalPressed()) Close();
        }

        private void Apply()
        {
            float e = 1f - (1f - _t) * (1f - _t); // ease-out
            if (_group != null) _group.alpha = e;
            if (_card != null) { float s = 0.94f + 0.06f * e; _card.localScale = new Vector3(s, s, 1f); }
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            if (_group != null) _group.blocksRaycasts = false;
            if (_current == this) _current = null;
            PartyUiInputGate.Set(GateOwner, false);
        }

        private void CloseImmediate()
        {
            if (_current == this) _current = null;
            PartyUiInputGate.Set(GateOwner, false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_current == this) { _current = null; PartyUiInputGate.Set(GateOwner, false); }
        }
    }

    /// <summary>Brilho/realce suave no hover (cartão de habilidade e botões do modal do slot); o cartão atual pulsa de leve.</summary>
    public sealed class SkillPickerCellHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image Glow, Border, Fill;
        public RectTransform Rect;
        public Color TierColor, BorderBase, FillBase, GlowBase;
        public bool IsCurrent, IsButton;
        private float _hover;
        private bool _inside;

        public void OnPointerEnter(PointerEventData e) { _inside = true; }
        public void OnPointerExit(PointerEventData e) { _inside = false; }
        private void OnDisable() { _inside = false; _hover = 0f; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = _inside ? 1f : 0f;
            _hover = HudUiKit.CheapMotion ? target : Mathf.MoveTowards(_hover, target, dt * 9f);
            float pulse = IsCurrent && !HudUiKit.CheapMotion ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f) : 0f;
            if (Glow != null)
            {
                var c = TierColor; c.a = Mathf.Max(IsButton ? 0.45f : 0.55f, 0f) * _hover + 0.18f * pulse;
                Glow.color = c;
            }
            if (Border != null)
                Border.color = Color.Lerp(BorderBase, new Color(TierColor.r, TierColor.g, TierColor.b, 1f), Mathf.Clamp01(_hover + 0.35f * pulse));
            if (Fill != null)
                Fill.color = Color.Lerp(FillBase, new Color(Mathf.Min(1f, FillBase.r + 0.07f), Mathf.Min(1f, FillBase.g + 0.09f), Mathf.Min(1f, FillBase.b + 0.14f), FillBase.a), _hover);
            if (Rect != null)
            {
                float s = 1f + 0.015f * _hover;
                Rect.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
