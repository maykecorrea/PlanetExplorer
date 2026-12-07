using System;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>HUD do Mundo dos Sonhos (uGUI próprio, sem pausar o mundo): título do sonho, região, sono, ACORDAR, falas, prompts, flash e vinheta.</summary>
    public sealed class DreamHud : MonoBehaviour
    {
        private Canvas _canvas;
        private Font _font;
        private Text _tierText, _regionText, _promptText, _lineText, _toastText, _hintText, _timerText;
        private Image _sleepFill, _flash, _vignette, _hpFill, _hpBack, _lineBack;
        private Button _wakeButton;
        private float _lineT, _toastT, _regionT, _flashT, _flashDur;
        private Color _flashColor;
        public event Action WakeClicked;

        public static DreamHud Create(Transform parent)
        {
            var go = new GameObject("DreamHud");
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<DreamHud>();
            hud.Build();
            return hud;
        }

        private Text MakeText(string name, Transform parent, int size, TextAnchor anchor, Color color, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sizeDelta, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            var t = go.AddComponent<Text>(); t.font = _font; t.fontSize = size; t.alignment = anchor; t.color = color; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0.05f, 0f, 0.1f, 0.9f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        private Image MakeImage(string name, Transform parent, Color c, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
            return img;
        }

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = gameObject.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 400;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var root = transform;

            // vinheta de aviso (últimos 8 s) — textura radial procedural
            _vignette = MakeImage("WakeVignette", root, new Color(0.85f, 0.75f, 1f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _vignette.sprite = MakeVignetteSprite();
            _flash = MakeImage("TeleportFlash", root, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var tl = new Vector2(0, 1);
            _tierText = MakeText("Tier", root, 30, TextAnchor.UpperLeft, new Color(1f, 0.86f, 0.55f), tl, tl, new Vector2(290, -40), new Vector2(520, 44), FontStyle.Bold);
            _regionText = MakeText("Region", root, 22, TextAnchor.UpperLeft, new Color(0.88f, 0.84f, 1f, 0f), tl, tl, new Vector2(290, -78), new Vector2(520, 34));

            // barra de sono (fina, dourada) + tempo
            var tc = new Vector2(0.5f, 1);
            MakeImage("SleepBack", root, new Color(0.08f, 0.04f, 0.15f, 0.55f), tc, tc, new Vector2(0, -34), new Vector2(520, 8));
            _sleepFill = MakeImage("SleepFill", root, new Color(1f, 0.82f, 0.48f, 0.95f), tc, tc, new Vector2(0, -34), new Vector2(520, 8));
            _sleepFill.rectTransform.pivot = new Vector2(0f, 0.5f); _sleepFill.rectTransform.anchoredPosition = new Vector2(-260, -34);
            _timerText = MakeText("SleepTimer", root, 18, TextAnchor.MiddleCenter, new Color(0.95f, 0.9f, 1f, 0.85f), tc, tc, new Vector2(0, -58), new Vector2(300, 26));

            // botão ACORDAR
            var tr = new Vector2(1, 1);
            var btnImg = MakeImage("WakeButton", root, new Color(0.14f, 0.07f, 0.26f, 0.82f), tr, tr, new Vector2(-150, -48), new Vector2(220, 56));
            btnImg.raycastTarget = true;
            _wakeButton = btnImg.gameObject.AddComponent<Button>();
            var colors = _wakeButton.colors; colors.highlightedColor = new Color(0.4f, 0.25f, 0.6f); colors.pressedColor = new Color(0.6f, 0.4f, 0.9f); _wakeButton.colors = colors;
            _wakeButton.onClick.AddListener(() => WakeClicked?.Invoke());
            var border = MakeImage("WakeBorder", btnImg.transform, new Color(1f, 0.82f, 0.48f, 0.9f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(0, 2));
            border.rectTransform.pivot = new Vector2(0.5f, 0f);
            var wakeLabel = MakeText("WakeLabel", btnImg.transform, 24, TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.75f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            wakeLabel.name = "WakeLabel";

            // fala (vaso / sussurros)
            var bc = new Vector2(0.5f, 0);
            _lineBack = MakeImage("LineBack", root, new Color(0.06f, 0.03f, 0.12f, 0f), bc, bc, new Vector2(0, 250), new Vector2(1100, 86));
            _lineText = MakeText("Line", root, 30, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.9f, 0f), bc, bc, new Vector2(0, 250), new Vector2(1060, 80), FontStyle.Italic);
            _promptText = MakeText("Prompt", root, 26, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f, 0f), bc, bc, new Vector2(0, 160), new Vector2(900, 40), FontStyle.Bold);
            _toastText = MakeText("Toast", root, 26, TextAnchor.MiddleCenter, new Color(0.85f, 1f, 0.9f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1000, 40));
            _hintText = MakeText("Hints", root, 18, TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 1f, 0.7f), bc, bc, new Vector2(0, 40), new Vector2(1400, 28));

            // vida (só no Pesadelo)
            var bl = new Vector2(0, 0);
            _hpBack = MakeImage("HpBack", root, new Color(0.1f, 0f, 0.04f, 0.75f), bl, bl, new Vector2(230, 70), new Vector2(360, 18));
            _hpFill = MakeImage("HpFill", root, new Color(0.95f, 0.15f, 0.3f, 1f), bl, bl, new Vector2(50, 70), new Vector2(360, 18));
            _hpFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            SetHpVisible(false);
        }

        private static Sprite MakeVignetteSprite()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DreamVignette" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.15f, r));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        public void SetWakeLabel(string s)
        {
            var t = _wakeButton != null ? _wakeButton.GetComponentInChildren<Text>() : null;
            if (t != null) t.text = s;
        }

        public void SetTier(string title, Color color) { _tierText.text = title; _tierText.color = color; }
        public void SetHints(string s) { _hintText.text = s; }
        public void SetRegion(string s) { if (_regionText.text == s) return; _regionText.text = s; _regionT = 4f; }
        public void SetPrompt(string s) { _promptText.text = s ?? ""; _promptText.color = new Color(1f, 0.92f, 0.7f, string.IsNullOrEmpty(s) ? 0f : 1f); }
        public void ShowLine(string s, float seconds) { _lineText.text = s; _lineT = seconds; }
        public void Toast(string s, float seconds = 3f) { _toastText.text = s; _toastT = seconds; }
        public void Flash(Color c, float seconds) { _flashColor = c; _flashT = seconds; _flashDur = seconds; }
        public void SetSleep(float remaining01, float remainingSeconds)
        {
            _sleepFill.rectTransform.sizeDelta = new Vector2(520f * Mathf.Clamp01(remaining01), 8f);
            int s = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            _timerText.text = $"{s / 60}:{s % 60:00}";
        }
        public void SetWarning(float alpha) { var c = _vignette.color; c.a = alpha; _vignette.color = c; }
        public void SetHpVisible(bool v) { _hpBack.gameObject.SetActive(v); _hpFill.gameObject.SetActive(v); }
        public void SetHp(float k) { _hpFill.rectTransform.sizeDelta = new Vector2(360f * Mathf.Clamp01(k), 18f); }
        public void SetVignetteTint(Color c) { var a = _vignette.color.a; _vignette.color = new Color(c.r, c.g, c.b, a); }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_lineT > 0f) _lineT -= dt;
            float la = Mathf.Clamp01(_lineT / 0.3f);
            _lineText.color = new Color(1f, 0.95f, 0.9f, la);
            _lineBack.color = new Color(0.06f, 0.03f, 0.12f, 0.6f * la);
            if (_toastT > 0f) _toastT -= dt;
            _toastText.color = new Color(0.85f, 1f, 0.9f, Mathf.Clamp01(_toastT / 0.4f));
            if (_regionT > 0f) _regionT -= dt;
            _regionText.color = new Color(0.88f, 0.84f, 1f, Mathf.Clamp01(_regionT / 0.8f));
            if (_flashT > 0f)
            {
                _flashT -= dt;
                float k = _flashDur > 0f ? _flashT / _flashDur : 0f;
                float a = k > 0.5f ? (1f - k) * 2f : k * 2f; // sobe e desce
                _flash.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, Mathf.Clamp01(a));
            }
            else if (_flash.color.a > 0f) _flash.color = new Color(1, 1, 1, 0);
        }

        /// <summary>Meio do flash (tela coberta): hora de teleportar sem o jogador ver o salto.</summary>
        public bool FlashAtPeak => _flashT > 0f && _flashDur > 0f && _flashT <= _flashDur * 0.5f;
    }
}
