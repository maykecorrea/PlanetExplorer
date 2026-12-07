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
    /// Modal do combate (botão direito num slot da barra): lista TODAS as habilidades desbloqueadas
    /// (arte, nome, nível, custo de MP, recarga). Clicar numa substitui a do slot; se ela já estava em outro
    /// slot, os dois trocam de lugar. Esc, clique fora ou CANCELAR fecham sem mudar nada.
    /// Segura o input do mundo (PartyUiInputGate) enquanto está aberto e entra com fade + leve zoom.
    /// </summary>
    public sealed class SkillHotbarPickerModal : MonoBehaviour
    {
        public const string GateOwner = "hotbar-picker";
        private const float OpenSeconds = 0.14f;

        private static SkillHotbarPickerModal _current;
        public static bool IsOpen => _current != null;

        private GameSession _session;
        private CombatUnitState _unit;
        private int _slot;
        private Font _font;
        private CanvasGroup _group;
        private RectTransform _card;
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
            m._font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var bg = GetComponent<Image>();
            bg.color = new Color(0.01f, 0.02f, 0.05f, 0.62f);
            bg.raycastTarget = true; // engole cliques: o mundo e a barra não recebem nada por baixo
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;

            // clicar fora fecha
            var outside = gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.targetGraphic = bg;
            outside.onClick.AddListener(Close);

            var unlocked = _session.GetUnlockedHotbarSkills(_unit);
            string currentId = SkillHotbarBindings.GetBoundId(_unit, _slot);

            const float rowH = 54f;
            const float cardW = 460f;
            int rows = Mathf.Max(1, unlocked.Count);
            float listH = Mathf.Min(rows * (rowH + 6f), 6.5f * (rowH + 6f));
            float cardH = 24f + 22f + 18f + 14f + listH + 12f + 36f + 22f;

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(transform, false);
            _card = (RectTransform)cardGo.transform;
            _card.anchorMin = _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(cardW, cardH);
            var cardImg = cardGo.GetComponent<Image>();
            cardImg.color = new Color(0.03f, 0.05f, 0.11f, 0.97f);
            cardImg.raycastTarget = true; // clique no card não fecha (o Button vazio absorve o clique antes do fundo)
            var absorb = cardGo.GetComponent<Button>();
            absorb.transition = Selectable.Transition.None;
            absorb.targetGraphic = cardImg;
            HudUiKit.AddFrame(cardGo.transform, HudUiKit.TexDeityGold);

            float y = -24f;
            var title = Label(cardGo.transform, L("hotbar.picker.title", _slot + 1), 15, FontStyle.Bold, new Color(1f, 0.86f, 0.46f), TextAnchor.UpperCenter);
            Place(title, 20f, y, cardW - 40f, 22f);
            y -= 22f;
            var hint = Label(cardGo.transform, L("hotbar.picker.hint"), 11, FontStyle.Normal, new Color(0.62f, 0.78f, 0.95f), TextAnchor.UpperCenter);
            Place(hint, 20f, y, cardW - 40f, 18f);
            y -= 18f + 14f;

            // lista (rolável quando passa de 6,5 linhas)
            var viewGo = new GameObject("List", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewGo.transform.SetParent(cardGo.transform, false);
            var viewRt = (RectTransform)viewGo.transform;
            Place(viewRt, 24f, y, cardW - 48f, listH);
            viewGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewGo.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero; crt.sizeDelta = new Vector2(0f, 0f);
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f; vlg.childControlWidth = true; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewGo.GetComponent<ScrollRect>();
            scroll.viewport = viewRt; scroll.content = crt;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 26f;

            if (unlocked.Count == 0)
            {
                var none = Label(content.transform, L("hotbar.picker.none"), 12, FontStyle.Italic, new Color(0.7f, 0.76f, 0.86f), TextAnchor.MiddleCenter);
                var le = none.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = rowH;
            }
            for (int i = 0; i < unlocked.Count; i++)
                BuildRow(content.transform, unlocked[i], string.Equals(unlocked[i].SkillId, currentId, StringComparison.OrdinalIgnoreCase), rowH);

            y -= listH + 12f;

            // esvaziar (só se há skill no slot) + cancelar
            bool hasCurrent = !string.IsNullOrEmpty(currentId);
            float bw = hasCurrent ? 170f : 0f;
            if (hasCurrent)
            {
                var clear = MakeButton(cardGo.transform, L("hotbar.picker.clear"), new Color(0.30f, 0.10f, 0.12f, 0.95f), new Color(1f, 0.62f, 0.58f));
                Place((RectTransform)clear.transform, cardW * 0.5f - bw - 8f, y, bw, 32f);
                clear.onClick.AddListener(() => { _session.ClearHotbarSlot(_slot, _unit); Changed(); Close(); });
            }
            var cancel = MakeButton(cardGo.transform, L("hotbar.assign.cancel"), new Color(0.07f, 0.12f, 0.24f, 0.95f), new Color(0.80f, 0.90f, 1f));
            Place((RectTransform)cancel.transform, hasCurrent ? cardW * 0.5f + 8f : (cardW - 170f) * 0.5f, y, 170f, 32f);
            cancel.onClick.AddListener(Close);
        }

        private void BuildRow(Transform parent, ClassSkillBarSlotData d, bool isCurrent, float rowH)
        {
            var go = new GameObject("Row_" + d.SkillId, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = rowH;
            var img = go.GetComponent<Image>();
            Color idle = isCurrent ? new Color(0.14f, 0.20f, 0.12f, 0.92f) : new Color(0.06f, 0.10f, 0.20f, 0.92f);
            img.color = idle;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.5f, 1.4f, 0.9f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            string id = d.SkillId;
            btn.onClick.AddListener(() =>
            {
                var res = _session.AssignHotbarSlot(_slot, id, _unit);
                if (res.Ok) Changed();
                Close();
            });

            // arte enche o quadrado (sem disco atrás)
            var icoGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            icoGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)icoGo.transform;
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(6f, 0f);
            irt.sizeDelta = new Vector2(rowH - 12f, rowH - 12f);
            var ico = icoGo.GetComponent<RawImage>();
            ico.texture = CombatSkillIconResolver.Resolve(d.IconKey, d.OwnerClassId);
            ico.raycastTarget = false;

            bool en = LocalizationCatalog.IsEnglishActive;
            string name = en ? LocalizationCatalog.TranslateText(d.DisplayName) : d.DisplayName;
            var nameTxt = Label(go.transform, name, 14, FontStyle.Bold, new Color(1f, 0.92f, 0.62f), TextAnchor.UpperLeft);
            Place(nameTxt, rowH, -7f, 250f, 20f);
            string cd = d.IsBasicFreeSkill ? "0s" : $"{d.CooldownTotalSeconds:0}s";
            var stats = Label(go.transform, L("hotbar.picker.stats", d.RequiredLevel, d.MpCost, cd), 11, FontStyle.Normal, new Color(0.55f, 0.88f, 1f), TextAnchor.UpperLeft);
            Place(stats, rowH, -28f, 300f, 18f);

            string tag = isCurrent ? L("hotbar.picker.current") : (d.SlotIndex >= 0 ? L("hotbar.picker.in_slot", d.SlotIndex + 1) : "");
            if (tag.Length > 0)
            {
                var t = Label(go.transform, tag, 10, FontStyle.Bold, isCurrent ? new Color(0.5f, 1f, 0.7f) : new Color(0.75f, 0.8f, 0.9f), TextAnchor.MiddleRight);
                var trt = (RectTransform)t.transform;
                trt.anchorMin = new Vector2(1f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f); trt.pivot = new Vector2(1f, 0.5f);
                trt.anchoredPosition = new Vector2(-12f, 0f); trt.sizeDelta = new Vector2(120f, 20f);
            }
        }

        private void Changed()
        {
            _onChanged?.Invoke();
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

        private static void Place(Graphic g, float x, float y, float w, float h) => Place((RectTransform)g.transform, x, y, w, h);

        /// <summary>Posiciona a partir do canto superior esquerdo do pai (x para a direita, y negativo para baixo).</summary>
        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private Button MakeButton(Transform parent, string text, Color bg, Color fg)
        {
            var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bg;
            var b = go.GetComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            var t = Label(go.transform, text, 12, FontStyle.Bold, fg, TextAnchor.MiddleCenter);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            return b;
        }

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
            _t = Mathf.Min(1f, _t + dt / OpenSeconds);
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
}
