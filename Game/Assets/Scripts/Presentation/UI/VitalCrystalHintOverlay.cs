using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Toasts de vidro cósmico chanfrado, ancorados perto das barras de HP/MP.
    /// Mostram ícone da poção, runa da tecla atual e o checkbox
    /// "Não visualizar mais esta dica". O clique no toast não vai para o mundo
    /// (<see cref="IsPointerOverInteractive"/>); teclas de combate seguem livres.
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
        private ToastView _baseRest;
        private GameSession _session;
        private HudConsumableQuickBar _bar;
        private bool _hudVisible = true;
        private bool _pointerOver;

        public VitalCrystalHintTracker Tracker => _tracker;
        public ToastView LifeToast => _life;
        public ToastView ManaToast => _mana;
        public ToastView BaseRestToast => _baseRest;

        /// <summary>Disparado 1 única vez quando a vida cai abaixo do limiar para revelar/marcar a Base no mapa.</summary>
        public event Action OnBaseHealRevealRequested;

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
            if (_baseRest == null)
                _baseRest = BuildToast("BaseHealHint", CrystalHintKind.BaseRest, new Vector2(-170f, 330f));

            _tracker.OnBaseRevealTriggered -= HandleTrackerBaseReveal;
            _tracker.OnBaseRevealTriggered += HandleTrackerBaseReveal;

            _instance = this;
            GameSettingsManager.OnSettingsChanged -= OnSettingsChanged;
            GameSettingsManager.OnSettingsChanged += OnSettingsChanged;
        }

        private void HandleTrackerBaseReveal()
        {
            OnBaseHealRevealRequested?.Invoke();
        }

        public void NotifyRestedAtBase()
        {
            _tracker.NotifyRestedAtBase();
            _baseRest?.SetWanted(false);
        }

        private void OnEnable() { _instance = this; }

        private void OnDisable()
        {
            if (_instance == this) _instance = null;
            _pointerOver = false;
        }

        private void OnDestroy()
        {
            _tracker.OnBaseRevealTriggered -= HandleTrackerBaseReveal;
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
                _baseRest?.HideImmediate();
            }
        }

        public void TickVitals(int hp, int maxHp, int mp, int maxMp)
        {
            if (!_hudVisible)
            {
                _life?.SetWanted(false);
                _mana?.SetWanted(false);
                _baseRest?.SetWanted(false);
                return;
            }

            _tracker.TickWithInventory(hp, maxHp, mp, maxMp, _session);
            RefreshToast(_life, CrystalHintKind.Life, _tracker.LifeVisible, VitalCrystalHintRules.ResolveLifeKeycap());
            RefreshToast(_mana, CrystalHintKind.Mana, _tracker.ManaVisible,
                VitalCrystalHintRules.ResolveManaKeycap(_session, _bar));
            RefreshToast(_baseRest, CrystalHintKind.BaseRest, _tracker.BaseRestVisible,
                VitalCrystalHintRules.ResolveBaseMapKeycap());
        }

        /// <summary>Força o toast visível (captura / testes visuais), com fade já no 1.</summary>
        public void ShowImmediateForCapture(CrystalHintKind kind, string keycap = null)
        {
            var toast = kind == CrystalHintKind.Life ? _life : (kind == CrystalHintKind.BaseRest ? _baseRest : _mana);
            if (toast == null) return;
            if (string.IsNullOrEmpty(keycap))
            {
                keycap = kind == CrystalHintKind.Life
                    ? VitalCrystalHintRules.ResolveLifeKeycap()
                    : (kind == CrystalHintKind.BaseRest
                        ? VitalCrystalHintRules.ResolveBaseMapKeycap()
                        : VitalCrystalHintRules.ResolveManaKeycap(_session, _bar));
            }
            toast.SetMessage(VitalCrystalHintRules.FormatMessage(keycap, kind));
            toast.SetChecked(false);
            toast.ShowImmediate();
        }

        public void HideImmediateForCapture()
        {
            _life?.HideImmediate();
            _mana?.HideImmediate();
            _baseRest?.HideImmediate();
        }

        /// <summary>Congela aura e poeira num instante fotogênico (captura em batch, sem Update).</summary>
        public void SampleVisuals(float unscaledTime)
        {
            _life?.TickAtmosphere(unscaledTime, 0f);
            _mana?.TickAtmosphere(unscaledTime, 0f);
            _baseRest?.TickAtmosphere(unscaledTime, 0f);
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
            float t = Time.unscaledTime;
            if (_life != null)
            {
                _life.StepFade(dt);
                _life.TickAtmosphere(t, dt);
            }
            if (_mana != null)
            {
                _mana.StepFade(dt);
                _mana.TickAtmosphere(t, dt);
            }
            if (_baseRest != null)
            {
                _baseRest.StepFade(dt);
                _baseRest.TickAtmosphere(t, dt);
            }
            _pointerOver = (_life != null && _life.IsPointerInside)
                        || (_mana != null && _mana.IsPointerInside)
                        || (_baseRest != null && _baseRest.IsPointerInside);
        }

        private void OnSettingsChanged()
        {
            if (!GameSettingsManager.ShowLifeCrystalHint) _life?.SetWanted(false);
            if (!GameSettingsManager.ShowManaCrystalHint) _mana?.SetWanted(false);
            if (!GameSettingsManager.ShowBaseHealHint) _baseRest?.SetWanted(false);
        }

        private ToastView BuildToast(string name, CrystalHintKind kind, Vector2 pos)
        {
            Color neon = VitalCrystalHintArt.NeonOf(kind);

            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(VerticalLayoutGroup));
            var rt = (RectTransform)go.transform;
            go.transform.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(320f, 90f);

            // Imagem invisível só para raycast; a pele visual é a placa chanfrada.
            var hit = go.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.01f);
            hit.raycastTarget = true;

            var cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(
                VitalCrystalHintArt.Space16,
                VitalCrystalHintArt.Space16,
                VitalCrystalHintArt.Space12,
                VitalCrystalHintArt.Space12);
            vlg.spacing = VitalCrystalHintArt.Space8;
            vlg.childAlignment = TextAnchor.MiddleLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var hover = go.AddComponent<ToastPointerSink>();

            var glowGo = Decor(go.transform, "Glow", ignoreLayout: true);
            var glowRt = (RectTransform)glowGo.transform;
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.offsetMin = new Vector2(-36f, -22f);
            glowRt.offsetMax = new Vector2(36f, 22f);
            var glow = glowGo.AddComponent<Image>();
            glow.sprite = VitalCrystalHintArt.Glow(kind);
            glow.type = Image.Type.Simple;
            glow.color = Color.white;
            glow.raycastTarget = false;
            glow.preserveAspect = false;

            var glassGo = Decor(go.transform, "Glass", ignoreLayout: true);
            var glassRt = (RectTransform)glassGo.transform;
            glassRt.anchorMin = Vector2.zero;
            glassRt.anchorMax = Vector2.one;
            glassRt.offsetMin = glassRt.offsetMax = Vector2.zero;
            var glass = glassGo.AddComponent<Image>();
            glass.sprite = VitalCrystalHintArt.Glass(kind);
            glass.type = Image.Type.Sliced;
            glass.pixelsPerUnitMultiplier = 1.15f;
            glass.color = Color.white;
            glass.raycastTarget = false;
            var mask = glassGo.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            var dustGo = new GameObject("Dust", typeof(RectTransform));
            dustGo.transform.SetParent(glassGo.transform, false);
            var dustRt = (RectTransform)dustGo.transform;
            dustRt.anchorMin = Vector2.zero;
            dustRt.anchorMax = Vector2.one;
            dustRt.offsetMin = dustRt.offsetMax = Vector2.zero;

            var sparks = SeedSparks(dustRt, kind);

            var msgRow = new GameObject("MessageRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            msgRow.transform.SetParent(go.transform, false);
            var hlg = msgRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = VitalCrystalHintArt.Space12;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var msgRowLe = msgRow.GetComponent<LayoutElement>();
            msgRowLe.minHeight = msgRowLe.preferredHeight = 40f;

            var iconWell = new GameObject("PotionIcon", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(LayoutElement));
            iconWell.transform.SetParent(msgRow.transform, false);
            var wellImg = iconWell.GetComponent<Image>();
            wellImg.sprite = VitalCrystalHintArt.CircleMask();
            wellImg.color = Color.white;
            wellImg.raycastTarget = false;
            // Só recorta; o disco sólido preto engolia o frasco do pot_heal (JPG).
            iconWell.GetComponent<Mask>().showMaskGraphic = false;
            var wellLe = iconWell.GetComponent<LayoutElement>();
            wellLe.minWidth = wellLe.minHeight = wellLe.preferredWidth = wellLe.preferredHeight = 40f;
            wellLe.flexibleWidth = 0f;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(iconWell.transform, false);
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(2f, 2f);
            iconRt.offsetMax = new Vector2(-2f, -2f);
            var icon = iconGo.GetComponent<RawImage>();
            icon.raycastTarget = false;
            VitalCrystalHintArt.ApplyPotionIcon(icon, kind);

            var keyChip = new GameObject("Keycap", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            keyChip.transform.SetParent(msgRow.transform, false);
            var keyImg = keyChip.GetComponent<Image>();
            keyImg.sprite = VitalCrystalHintArt.Crystal(kind);
            keyImg.type = Image.Type.Simple;
            keyImg.preserveAspect = true;
            keyImg.color = Color.white;
            keyImg.raycastTarget = false;
            var keyLe = keyChip.GetComponent<LayoutElement>();
            keyLe.minWidth = 34f;
            keyLe.preferredWidth = 36f;
            keyLe.minHeight = keyLe.preferredHeight = 40f;
            keyLe.flexibleWidth = 0f;

            var keyLblGo = new GameObject("Key", typeof(RectTransform), typeof(Text));
            keyLblGo.transform.SetParent(keyChip.transform, false);
            var keyLblRt = (RectTransform)keyLblGo.transform;
            keyLblRt.anchorMin = Vector2.zero;
            keyLblRt.anchorMax = Vector2.one;
            keyLblRt.offsetMin = new Vector2(2f, 4f);
            keyLblRt.offsetMax = new Vector2(-2f, -4f);
            var keyLbl = keyLblGo.GetComponent<Text>();
            keyLbl.font = _font;
            keyLbl.fontSize = 16;
            keyLbl.fontStyle = FontStyle.Bold;
            keyLbl.alignment = TextAnchor.MiddleCenter;
            keyLbl.color = VitalCrystalHintArt.TextTitle;
            keyLbl.raycastTarget = false;
            var keySh = keyLblGo.AddComponent<Shadow>();
            keySh.effectColor = new Color(neon.r, neon.g, neon.b, 0.85f);
            keySh.effectDistance = new Vector2(0f, 0f);
            var keyDrop = keyLblGo.AddComponent<Outline>();
            keyDrop.effectColor = new Color(0f, 0f, 0f, 0.85f);
            keyDrop.effectDistance = new Vector2(1f, -1f);

            var msgGo = new GameObject("Message", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            msgGo.transform.SetParent(msgRow.transform, false);
            var msg = msgGo.GetComponent<Text>();
            msg.font = _font;
            msg.fontSize = 18;
            msg.fontStyle = FontStyle.Bold;
            msg.alignment = TextAnchor.MiddleLeft;
            msg.color = VitalCrystalHintArt.TextTitle;
            msg.raycastTarget = false;
            msg.horizontalOverflow = HorizontalWrapMode.Overflow;
            msg.verticalOverflow = VerticalWrapMode.Overflow;
            var msgSh = msgGo.AddComponent<Shadow>();
            msgSh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            msgSh.effectDistance = new Vector2(1f, -1f);
            var msgGlow = msgGo.AddComponent<Outline>();
            msgGlow.effectColor = new Color(neon.r, neon.g, neon.b, 0.35f);
            msgGlow.effectDistance = new Vector2(0.6f, -0.6f);

            var checkRow = new GameObject("DismissRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(Button), typeof(LayoutElement));
            checkRow.transform.SetParent(go.transform, false);
            var chlg = checkRow.GetComponent<HorizontalLayoutGroup>();
            chlg.spacing = VitalCrystalHintArt.Space8;
            chlg.childAlignment = TextAnchor.MiddleLeft;
            chlg.childControlWidth = true;
            chlg.childControlHeight = true;
            chlg.childForceExpandWidth = false;
            chlg.childForceExpandHeight = false;
            checkRow.GetComponent<LayoutElement>().minHeight = 18f;
            var checkHit = checkRow.AddComponent<Image>();
            checkHit.color = new Color(0f, 0f, 0f, 0f);
            checkHit.raycastTarget = true;

            var box = new GameObject("CheckBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            box.transform.SetParent(checkRow.transform, false);
            var boxImg = box.GetComponent<Image>();
            boxImg.sprite = VitalCrystalHintArt.CheckFrame(kind);
            boxImg.preserveAspect = true;
            boxImg.raycastTarget = false;
            var boxLe = box.GetComponent<LayoutElement>();
            boxLe.minWidth = boxLe.minHeight = boxLe.preferredWidth = boxLe.preferredHeight = 18f;
            boxLe.flexibleWidth = 0f;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(box.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = VitalCrystalHintArt.CheckFill(kind);
            fill.preserveAspect = true;
            fill.raycastTarget = false;
            fill.enabled = false;

            var markGo = new GameObject("Mark", typeof(RectTransform), typeof(Text));
            markGo.transform.SetParent(box.transform, false);
            var markRt = (RectTransform)markGo.transform;
            markRt.anchorMin = Vector2.zero;
            markRt.anchorMax = Vector2.one;
            markRt.offsetMin = markRt.offsetMax = Vector2.zero;
            var mark = markGo.GetComponent<Text>();
            mark.font = _font;
            mark.fontSize = 12;
            mark.fontStyle = FontStyle.Bold;
            mark.alignment = TextAnchor.MiddleCenter;
            mark.color = VitalCrystalHintArt.TextTitle;
            mark.text = "";
            mark.raycastTarget = false;

            var dismissGo = new GameObject("DismissLabel", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            dismissGo.transform.SetParent(checkRow.transform, false);
            var dismiss = dismissGo.GetComponent<Text>();
            dismiss.font = _font;
            dismiss.fontSize = 12;
            dismiss.alignment = TextAnchor.MiddleLeft;
            dismiss.color = new Color(VitalCrystalHintArt.TextBody.r, VitalCrystalHintArt.TextBody.g, VitalCrystalHintArt.TextBody.b, 0.92f);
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
                CheckFill = fill,
                Dismiss = dismiss,
                Pointer = hover,
                Glow = glow,
                Sparks = sparks,
                Kind = kind
            };

            var btn = checkRow.GetComponent<Button>();
            btn.targetGraphic = checkHit;
            btn.onClick.AddListener(() =>
            {
                view.SetChecked(true);
                if (kind == CrystalHintKind.Life)
                    GameSettingsManager.SetShowLifeCrystalHint(false);
                else if (kind == CrystalHintKind.BaseRest)
                {
                    GameSettingsManager.SetShowBaseHealHint(false);
                    _tracker.DismissBaseRest();
                }
                else
                    GameSettingsManager.SetShowManaCrystalHint(false);
                view.SetWanted(false);
            });

            view.HideImmediate();
            return view;
        }

        private static GameObject Decor(Transform parent, string name, bool ignoreLayout)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            if (ignoreLayout)
            {
                var le = go.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
            }
            return go;
        }

        private static SparkDot[] SeedSparks(RectTransform dustRt, CrystalHintKind kind)
        {
            var sprite = VitalCrystalHintArt.Spark();
            var tint = Color.Lerp(Color.white, VitalCrystalHintArt.NeonOf(kind), 0.35f);
            var dots = new SparkDot[8];
            var seeds = new[]
            {
                new Vector2(0.18f, 0.62f), new Vector2(0.42f, 0.78f), new Vector2(0.67f, 0.55f),
                new Vector2(0.86f, 0.70f), new Vector2(0.28f, 0.30f), new Vector2(0.55f, 0.22f),
                new Vector2(0.74f, 0.38f), new Vector2(0.48f, 0.50f)
            };
            for (int i = 0; i < dots.Length; i++)
            {
                var go = new GameObject("Spark" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(dustRt, false);
                var srt = (RectTransform)go.transform;
                float size = i % 3 == 0 ? 9f : (i % 2 == 0 ? 7f : 5f);
                srt.sizeDelta = new Vector2(size, size);
                srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0.5f);
                var img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.raycastTarget = false;
                img.color = tint;
                dots[i] = new SparkDot
                {
                    Rt = srt,
                    Graphic = img,
                    Uv = seeds[i],
                    Vel = new Vector2(0.012f + (i % 4) * 0.006f, 0.010f + (i % 3) * 0.005f) * ((i % 2 == 0) ? 1f : -1f),
                    Phase = i * 0.85f,
                    Size = size,
                    Tint = tint
                };
            }
            return dots;
        }

        public sealed class SparkDot
        {
            public RectTransform Rt;
            public Image Graphic;
            public Vector2 Uv;
            public Vector2 Vel;
            public float Phase;
            public float Size;
            public Color Tint;
        }

        public sealed class ToastView
        {
            public GameObject Root;
            public CanvasGroup Group;
            public Text Message;
            public Text Keycap;
            public Text CheckMark;
            public Image CheckFill;
            public Text Dismiss;
            public ToastPointerSink Pointer;
            public Image Glow;
            public SparkDot[] Sparks;
            public CrystalHintKind Kind;
            public bool Wanted;
            public float Alpha;

            public bool IsPointerInside => Pointer != null && Pointer.Inside && Root != null && Root.activeSelf && Group != null && Group.blocksRaycasts;

            public void SetMessage(string text)
            {
                // text chega no formato "[R] Usar Cristal de Vida".
                // A tecla vai na runa; a frase, ao lado, sem repetir o colchete.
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
                const float icon = 40f;
                const float key = 36f;
                const float gap = 12f;
                float row1 = icon + gap + key + gap + Measure(Message);
                float row2 = 18f + 8f + Measure(Dismiss);
                float w = Mathf.Ceil(Mathf.Max(row1, row2) + VitalCrystalHintArt.Space16 * 2f);
                float h = VitalCrystalHintArt.Space12 + 40f + VitalCrystalHintArt.Space8 + 18f + VitalCrystalHintArt.Space12;
                var rt = (RectTransform)Root.transform;
                float maxW = Kind == CrystalHintKind.BaseRest ? 660f : 480f;
                rt.sizeDelta = new Vector2(Mathf.Clamp(w, 280f, maxW), h);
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
                if (CheckFill != null) CheckFill.enabled = on;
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
                TickAtmosphere(0.42f, 0f);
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

            public void TickAtmosphere(float unscaledTime, float dt)
            {
                if (Root == null || !Root.activeSelf || Alpha <= 0.001f) return;

                if (Glow != null)
                {
                    float pulse = 0.62f + 0.38f * (0.5f + 0.5f * Mathf.Sin(unscaledTime * 2.15f));
                    var c = Glow.color;
                    c.a = pulse;
                    Glow.color = c;
                    float s = 1f + 0.035f * Mathf.Sin(unscaledTime * 2.15f);
                    Glow.rectTransform.localScale = new Vector3(s, s, 1f);
                }

                if (Sparks == null) return;
                var dust = Sparks.Length > 0 && Sparks[0].Rt != null ? Sparks[0].Rt.parent as RectTransform : null;
                Vector2 size = dust != null ? dust.rect.size : new Vector2(300f, 80f);
                if (size.x < 8f) size = new Vector2(300f, 80f);
                for (int i = 0; i < Sparks.Length; i++)
                {
                    var d = Sparks[i];
                    if (d == null || d.Rt == null) continue;
                    if (dt > 0f)
                    {
                        d.Uv += d.Vel * dt;
                        d.Uv.x = Mathf.Repeat(d.Uv.x, 1f);
                        d.Uv.y = Mathf.Repeat(d.Uv.y, 1f);
                    }
                    d.Rt.anchoredPosition = new Vector2((d.Uv.x - 0.5f) * size.x, (d.Uv.y - 0.5f) * size.y);
                    if (d.Graphic != null)
                    {
                        float twinkle = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(unscaledTime * 2.4f + d.Phase));
                        var c = d.Tint;
                        c.a = twinkle;
                        d.Graphic.color = c;
                    }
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
