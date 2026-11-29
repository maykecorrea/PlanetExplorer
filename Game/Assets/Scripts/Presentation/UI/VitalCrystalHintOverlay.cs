using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Toasts de vidro cósmico com neon, ancorados perto das barras de HP/MP no rodapé.
    /// Mostram a tecla atual e um checkbox "Não visualizar mais esta dica".
    /// O clique no toast não vai para o mundo (IsPointerOverInteractive); teclas de combate seguem livres.
    /// </summary>
    public sealed class VitalCrystalHintOverlay : MonoBehaviour
    {
        public const float FadeInSeconds = 0.18f;
        public const float FadeOutSeconds = 0.22f;

        private static VitalCrystalHintOverlay _instance;

        private Font _font;
        private readonly VitalCrystalHintTracker _tracker = new VitalCrystalHintTracker();
        private ToastView _life;
        private ToastView _mana;
        private GameSession _session;
        private HudConsumableQuickBar _bar;
        private bool _hudVisible = true;
        private bool _pointerOver;

        public VitalCrystalHintTracker Tracker => _tracker;
        public ToastView LifeToast => _life;
        public ToastView ManaToast => _mana;

        public static bool IsPointerOverInteractive() =>
            _instance != null && _instance.isActiveAndEnabled && _instance._pointerOver;

        public static VitalCrystalHintOverlay Build(Transform canvasRoot, Font font)
        {
            if (canvasRoot == null) return null;
            var existing = canvasRoot.GetComponentInChildren<VitalCrystalHintOverlay>(true);
            if (existing != null)
            {
                existing.Initialize(font);
                return existing;
            }

            var go = new GameObject("VitalCrystalHintOverlay", typeof(RectTransform), typeof(VitalCrystalHintOverlay));
            go.transform.SetParent(canvasRoot, false);
            var overlay = go.GetComponent<VitalCrystalHintOverlay>();
            overlay.Initialize(font);
            return overlay;
        }

        public void Initialize(Font font)
        {
            _font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var rt = (RectTransform)transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            if (_life == null)
                _life = BuildToast("LifeCrystalHint", CrystalHintKind.Life, new Vector2(-210f, 228f));
            if (_mana == null)
                _mana = BuildToast("ManaCrystalHint", CrystalHintKind.Mana, new Vector2(210f, 228f));

            _instance = this;
            GameSettingsManager.OnSettingsChanged -= OnSettingsChanged;
            GameSettingsManager.OnSettingsChanged += OnSettingsChanged;
        }

        private void OnEnable() { _instance = this; }

        private void OnDisable()
        {
            if (_instance == this) _instance = null;
            _pointerOver = false;
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= OnSettingsChanged;
            if (_instance == this) _instance = null;
        }

        public void Bind(GameSession session, HudConsumableQuickBar bar)
        {
            _session = session;
            _bar = bar;
        }

        public void SetHudVisible(bool visible)
        {
            _hudVisible = visible;
            if (!visible)
            {
                _life?.HideImmediate();
                _mana?.HideImmediate();
            }
        }

        public void TickVitals(int hp, int maxHp, int mp, int maxMp)
        {
            if (!_hudVisible)
            {
                _life?.SetWanted(false);
                _mana?.SetWanted(false);
                return;
            }

            _tracker.TickWithInventory(hp, maxHp, mp, maxMp, _session);
            RefreshToast(_life, CrystalHintKind.Life, _tracker.LifeVisible, VitalCrystalHintRules.ResolveLifeKeycap());
            RefreshToast(_mana, CrystalHintKind.Mana, _tracker.ManaVisible,
                VitalCrystalHintRules.ResolveManaKeycap(_session, _bar));
        }

        /// <summary>Força o toast visível (captura / testes visuais), com fade já no 1.</summary>
        public void ShowImmediateForCapture(CrystalHintKind kind, string keycap = null)
        {
            var toast = kind == CrystalHintKind.Life ? _life : _mana;
            if (toast == null) return;
            if (string.IsNullOrEmpty(keycap))
            {
                keycap = kind == CrystalHintKind.Life
                    ? VitalCrystalHintRules.ResolveLifeKeycap()
                    : VitalCrystalHintRules.ResolveManaKeycap(_session, _bar);
            }
            toast.SetMessage(VitalCrystalHintRules.FormatMessage(keycap, kind));
            toast.SetChecked(false);
            toast.ShowImmediate();
        }

        public void HideImmediateForCapture()
        {
            _life?.HideImmediate();
            _mana?.HideImmediate();
        }

        private void RefreshToast(ToastView toast, CrystalHintKind kind, bool wanted, string keycap)
        {
            if (toast == null) return;
            toast.SetMessage(VitalCrystalHintRules.FormatMessage(keycap, kind));
            toast.SetWanted(wanted);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_life != null) _life.StepFade(dt);
            if (_mana != null) _mana.StepFade(dt);
            _pointerOver = (_life != null && _life.IsPointerInside) || (_mana != null && _mana.IsPointerInside);
        }

        private void OnSettingsChanged()
        {
            if (!GameSettingsManager.ShowLifeCrystalHint) _life?.SetWanted(false);
            if (!GameSettingsManager.ShowManaCrystalHint) _mana?.SetWanted(false);
        }

        private ToastView BuildToast(string name, CrystalHintKind kind, Vector2 pos)
        {
            bool life = kind == CrystalHintKind.Life;
            Color neon = life ? new Color(1f, 0.38f, 0.55f, 0.95f) : new Color(0.35f, 0.85f, 1f, 0.95f);
            Color neonSoft = life ? new Color(0.85f, 0.20f, 0.55f, 0.55f) : new Color(0.45f, 0.35f, 1f, 0.55f);

            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Outline), typeof(VerticalLayoutGroup));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(280f, 72f);

            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.04f, 0.10f, 0.92f);
            bg.raycastTarget = true;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = neon;
            outline.effectDistance = new Vector2(1.6f, -1.6f);
            outline.useGraphicAlpha = true;

            var glow = go.AddComponent<Shadow>();
            glow.effectColor = neonSoft;
            glow.effectDistance = new Vector2(3f, -3f);

            var cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            // Largura é calculada em ApplyPreferredSizes (preferredWidth do Text no batch
            // costuma vir 0 com ContentSizeFitter — a moldura colapsava e o texto vazava).
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.MiddleLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var hover = go.AddComponent<ToastPointerSink>();

            var msgRow = new GameObject("MessageRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            msgRow.transform.SetParent(go.transform, false);
            var hlg = msgRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var keyChip = new GameObject("Keycap", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            keyChip.transform.SetParent(msgRow.transform, false);
            var keyImg = keyChip.GetComponent<Image>();
            keyImg.color = new Color(0.06f, 0.08f, 0.16f, 0.96f);
            keyImg.raycastTarget = false;
            var keyOut = keyChip.GetComponent<Outline>();
            keyOut.effectColor = neon;
            keyOut.effectDistance = new Vector2(1.2f, -1.2f);
            var keyLe = keyChip.GetComponent<LayoutElement>();
            keyLe.minWidth = 28f;
            keyLe.minHeight = 24f;
            keyLe.preferredHeight = 24f;

            var keyLblGo = new GameObject("Key", typeof(RectTransform), typeof(Text));
            keyLblGo.transform.SetParent(keyChip.transform, false);
            var keyLblRt = (RectTransform)keyLblGo.transform;
            keyLblRt.anchorMin = Vector2.zero;
            keyLblRt.anchorMax = Vector2.one;
            keyLblRt.offsetMin = new Vector2(6f, 1f);
            keyLblRt.offsetMax = new Vector2(-6f, -1f);
            var keyLbl = keyLblGo.GetComponent<Text>();
            keyLbl.font = _font;
            keyLbl.fontSize = 13;
            keyLbl.fontStyle = FontStyle.Bold;
            keyLbl.alignment = TextAnchor.MiddleCenter;
            keyLbl.color = neon;
            keyLbl.raycastTarget = false;

            var msgGo = new GameObject("Message", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            msgGo.transform.SetParent(msgRow.transform, false);
            var msg = msgGo.GetComponent<Text>();
            msg.font = _font;
            msg.fontSize = 15;
            msg.fontStyle = FontStyle.Bold;
            msg.alignment = TextAnchor.MiddleLeft;
            msg.color = new Color(0.92f, 0.95f, 1f, 1f);
            msg.raycastTarget = false;
            msg.horizontalOverflow = HorizontalWrapMode.Overflow;
            msg.verticalOverflow = VerticalWrapMode.Overflow;
            var msgSh = msgGo.AddComponent<Shadow>();
            msgSh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            msgSh.effectDistance = new Vector2(1f, -1f);

            var checkRow = new GameObject("DismissRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(Button));
            checkRow.transform.SetParent(go.transform, false);
            var chlg = checkRow.GetComponent<HorizontalLayoutGroup>();
            chlg.spacing = 8f;
            chlg.childAlignment = TextAnchor.MiddleLeft;
            chlg.childControlWidth = true;
            chlg.childControlHeight = true;
            chlg.childForceExpandWidth = false;
            chlg.childForceExpandHeight = false;
            var checkHit = checkRow.AddComponent<Image>();
            checkHit.color = new Color(0f, 0f, 0f, 0f);
            checkHit.raycastTarget = true;

            var box = new GameObject("CheckBox", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            box.transform.SetParent(checkRow.transform, false);
            var boxImg = box.GetComponent<Image>();
            boxImg.color = new Color(0.04f, 0.05f, 0.12f, 0.95f);
            boxImg.raycastTarget = false;
            var boxOut = box.GetComponent<Outline>();
            boxOut.effectColor = new Color(0.70f, 0.82f, 1f, 0.80f);
            boxOut.effectDistance = new Vector2(1f, -1f);
            var boxLe = box.GetComponent<LayoutElement>();
            boxLe.minWidth = boxLe.minHeight = boxLe.preferredWidth = boxLe.preferredHeight = 16f;

            var markGo = new GameObject("Mark", typeof(RectTransform), typeof(Text));
            markGo.transform.SetParent(box.transform, false);
            var markRt = (RectTransform)markGo.transform;
            markRt.anchorMin = Vector2.zero;
            markRt.anchorMax = Vector2.one;
            markRt.offsetMin = markRt.offsetMax = Vector2.zero;
            var mark = markGo.GetComponent<Text>();
            mark.font = _font;
            mark.fontSize = 13;
            mark.fontStyle = FontStyle.Bold;
            mark.alignment = TextAnchor.MiddleCenter;
            mark.color = neon;
            mark.text = "";
            mark.raycastTarget = false;

            var dismissGo = new GameObject("DismissLabel", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            dismissGo.transform.SetParent(checkRow.transform, false);
            var dismiss = dismissGo.GetComponent<Text>();
            dismiss.font = _font;
            dismiss.fontSize = 11;
            dismiss.alignment = TextAnchor.MiddleLeft;
            dismiss.color = new Color(0.72f, 0.78f, 0.90f, 0.95f);
            dismiss.text = VitalCrystalHintRules.DismissLabel;
            dismiss.raycastTarget = false;
            dismiss.horizontalOverflow = HorizontalWrapMode.Overflow;
            dismiss.verticalOverflow = VerticalWrapMode.Overflow;

            var view = new ToastView
            {
                Root = go,
                Group = cg,
                Message = msg,
                Keycap = keyLbl,
                CheckMark = mark,
                Dismiss = dismiss,
                Pointer = hover,
                Kind = kind
            };

            var btn = checkRow.GetComponent<Button>();
            btn.targetGraphic = checkHit;
            btn.onClick.AddListener(() =>
            {
                view.SetChecked(true);
                if (kind == CrystalHintKind.Life)
                    GameSettingsManager.SetShowLifeCrystalHint(false);
                else
                    GameSettingsManager.SetShowManaCrystalHint(false);
                view.SetWanted(false);
            });

            view.HideImmediate();
            return view;
        }

        public sealed class ToastView
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Text Message;
            public Text Keycap;
            public Text CheckMark;
            public Text Dismiss;
            public ToastPointerSink Pointer;
            public CrystalHintKind Kind;
            public bool Wanted;
            public float Alpha;

            public bool IsPointerInside => Pointer != null && Pointer.Inside && Root != null && Root.activeSelf && Group != null && Group.blocksRaycasts;

            public void SetMessage(string text)
            {
                // text chega no formato "[R] Usar Cristal de Vida".
                // A tecla vai no chip; a frase, ao lado, sem repetir o colchete.
                string raw = text ?? "";
                string cap = raw;
                string verb = raw;
                int a = raw.IndexOf('[');
                int b = raw.IndexOf(']');
                if (a >= 0 && b > a)
                {
                    cap = raw.Substring(a + 1, b - a - 1);
                    verb = b + 1 < raw.Length ? raw.Substring(b + 1).Trim() : raw;
                }
                if (Keycap != null) Keycap.text = cap;
                if (Message != null) Message.text = verb;
                ApplyPreferredSizes();
            }

            public void ApplyPreferredSizes()
            {
                if (Root == null) return;
                float row1 = 28f + 10f + Measure(Message);
                float row2 = 16f + 8f + Measure(Dismiss);
                float w = Mathf.Ceil(Mathf.Max(row1, row2) + 36f);
                float h = 12f + 12f + 24f + 8f + 18f + 4f;
                var rt = (RectTransform)Root.transform;
                rt.sizeDelta = new Vector2(Mathf.Clamp(w, 260f, 480f), h);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }

            private static float Measure(Text t)
            {
                if (t == null || string.IsNullOrEmpty(t.text)) return 0f;
                float measured = 0f;
                try
                {
                    var settings = t.GetGenerationSettings(new Vector2(2000f, 200f));
                    settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    var gen = t.cachedTextGeneratorForLayout;
                    if (gen != null)
                    {
                        measured = gen.GetPreferredWidth(t.text, settings);
                        if (t.pixelsPerUnit > 0.01f) measured /= t.pixelsPerUnit;
                    }
                }
                catch (Exception)
                {
                    measured = 0f;
                }
                // Fallback por caractere: no batch o gerador às vezes devolve 0.
                float approx = t.text.Length * t.fontSize * (t.fontStyle == FontStyle.Bold ? 0.68f : 0.58f);
                return Mathf.Max(measured, approx);
            }

            public void SetChecked(bool on)
            {
                if (CheckMark != null) CheckMark.text = on ? "✓" : "";
            }

            public void SetWanted(bool wanted)
            {
                Wanted = wanted;
                if (wanted && Root != null && !Root.activeSelf)
                {
                    Root.SetActive(true);
                    Alpha = Group != null ? Group.alpha : 0f;
                }
                if (Group != null)
                {
                    Group.blocksRaycasts = wanted;
                    Group.interactable = wanted;
                }
            }

            public void ShowImmediate()
            {
                Wanted = true;
                Alpha = 1f;
                if (Root != null) Root.SetActive(true);
                if (Group != null)
                {
                    Group.alpha = 1f;
                    Group.blocksRaycasts = true;
                    Group.interactable = true;
                }
                ApplyPreferredSizes();
            }

            public void HideImmediate()
            {
                Wanted = false;
                Alpha = 0f;
                if (Group != null)
                {
                    Group.alpha = 0f;
                    Group.blocksRaycasts = false;
                    Group.interactable = false;
                }
                if (Root != null) Root.SetActive(false);
                if (Pointer != null) Pointer.Inside = false;
            }

            public void StepFade(float dt)
            {
                if (Root == null || Group == null) return;
                float target = Wanted ? 1f : 0f;
                float dur = Wanted ? FadeInSeconds : FadeOutSeconds;
                if (dur <= 0.0001f) Alpha = target;
                else Alpha = Mathf.MoveTowards(Alpha, target, dt / dur);
                Group.alpha = Alpha;
                if (!Wanted && Alpha <= 0.001f && Root.activeSelf)
                {
                    Root.SetActive(false);
                    if (Pointer != null) Pointer.Inside = false;
                }
            }
        }

        public sealed class ToastPointerSink : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public bool Inside;

            public void OnPointerEnter(PointerEventData eventData) { Inside = true; }
            public void OnPointerExit(PointerEventData eventData) { Inside = false; }
        }
    }
}
