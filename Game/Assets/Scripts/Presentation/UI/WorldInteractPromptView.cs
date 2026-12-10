using System;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Botão flutuante world-to-screen sobre o interativo mais próximo ([F] Abrir Baú).
    /// Fade in/out, bob leve, clicável (dispara a mesma interação da tecla).
    /// Moldura: <see cref="HudUiKit.TexLoginFieldBar"/> (a mesma barra do campo de login),
    /// RawImage + Texture2D — sem Sprite.Create e sem caixa plana.
    /// </summary>
    public sealed class WorldInteractPromptView
    {
        public const float FadeSeconds = 0.18f;
        public const float BobPixels = 7f;
        public const float BobHz = 1.15f;
        public const float WorldHeightOffset = 1.85f;

        private RectTransform _root;
        private RectTransform _canvasRt;
        private CanvasGroup _group;
        private Text _label;
        private Button _button;
        private float _alpha;
        private bool _wantVisible;
        private string _text = "";
        private Action _onClick;

        public bool IsVisible => _wantVisible && _alpha > 0.05f;

        public void Ensure(Transform canvasRoot, Font font, Action onClick)
        {
            _onClick = onClick;
            if (_root != null) return;
            if (canvasRoot == null) return;

            var canvas = canvasRoot.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();

            _canvasRt = canvasRoot as RectTransform ?? canvasRoot.GetComponent<RectTransform>();

            var go = new GameObject("WorldInteractPrompt", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
            go.transform.SetParent(canvasRoot, false);
            _root = go.GetComponent<RectTransform>();
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.sizeDelta = new Vector2(320f, 52f);

            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.035f, 0.055f, 0.110f, 0.94f);
            bg.raycastTarget = true;

            var frame = HudUiKit.AddFrame(go.transform, HudUiKit.TexLoginFieldBar);
            if (frame != null && frame.texture != null)
                HudUiKit.HideImageIfPresent(go);

            _group = go.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _button = go.GetComponent<Button>();
            _button.transition = Selectable.Transition.ColorTint;
            var cols = _button.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(1.15f, 1.1f, 0.9f, 1f);
            cols.pressedColor = new Color(0.85f, 0.82f, 0.7f, 1f);
            cols.fadeDuration = 0.08f;
            _button.colors = cols;
            _button.onClick.AddListener(() => _onClick?.Invoke());

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            HudUiKit.PadWithNormalizedInsets(trt, HudUiKit.InsetLoginFieldBar);
            _label = textGo.AddComponent<Text>();
            _label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.fontSize = 20;
            _label.fontStyle = FontStyle.Bold;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = new Color(0.965f, 0.886f, 0.627f, 1f);
            _label.raycastTarget = false;
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var textOutline = textGo.AddComponent<Outline>();
            textOutline.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.85f);
            textOutline.effectDistance = new Vector2(1f, -1f);

            _root.gameObject.SetActive(false);
        }

        public void Tick(Camera cam, Vector3 worldPos, string text, bool visible, float dt)
        {
            if (_root == null) return;
            _wantVisible = visible && cam != null && !string.IsNullOrEmpty(text);
            if (_wantVisible) _text = text;
            if (_label != null && _wantVisible)
            {
                string display = PlanetDiscover.Core.LocalizationCatalog.TranslateText(_text);
                if (!string.Equals(_label.text, display, StringComparison.Ordinal))
                    _label.text = display;
            }

            float target = _wantVisible ? 1f : 0f;
            float step = FadeSeconds > 0.001f ? dt / FadeSeconds : 1f;
            _alpha = Mathf.MoveTowards(_alpha, target, step);
            if (_group != null)
            {
                _group.alpha = _alpha;
                _group.interactable = _alpha > 0.6f;
                _group.blocksRaycasts = _alpha > 0.6f;
            }

            bool show = _alpha > 0.01f;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

            Vector3 screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z < 0.05f)
            {
                _group.alpha = 0f;
                return;
            }

            Vector2 local = screen;
            if (_canvasRt != null)
            {
                Camera eventCam = null;
                var canvas = _canvasRt.GetComponentInParent<Canvas>();
                if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    eventCam = canvas.worldCamera != null ? canvas.worldCamera : cam;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, screen, eventCam, out local);
            }

            string displayForSize = _label != null && !string.IsNullOrEmpty(_label.text) ? _label.text : _text;
            float width = Mathf.Clamp(44f + (displayForSize != null ? displayForSize.Length * 11.2f : 80f), 190f, 680f);
            const float height = 52f;
            _root.sizeDelta = new Vector2(width, height);

            float bob = Mathf.Sin(Time.unscaledTime * (Mathf.PI * 2f * BobHz)) * BobPixels;
            float posX = local.x;
            float posY = local.y + bob;
            if (_canvasRt != null)
            {
                Rect canvasRect = _canvasRt.rect;
                const float marginX = 24f;
                const float marginBottom = 20f;
                const float marginTop = 84f;
                float halfW = width * 0.5f;
                float minX = canvasRect.xMin + halfW + marginX;
                float maxX = canvasRect.xMax - halfW - marginX;
                if (minX <= maxX)
                    posX = Mathf.Clamp(posX, minX, maxX);
                float minY = canvasRect.yMin + marginBottom;
                float maxY = canvasRect.yMax - height - marginTop;
                if (minY <= maxY)
                    posY = Mathf.Clamp(posY, minY, maxY);
            }
            _root.anchoredPosition = new Vector2(posX, posY);
        }

        public void Hide(float dt)
        {
            Tick(null, Vector3.zero, "", false, dt);
        }

        public static string CurrentInteractText(string socketOrLabel, bool socketIsName)
        {
            string verb = socketIsName
                ? WorldInteractPromptLogic.VerbForSocket(socketOrLabel)
                : (string.IsNullOrEmpty(socketOrLabel) ? "Interagir" : socketOrLabel);
            if (DesktopInputRouter.IsUsingGamepad)
                return (DesktopInputRouter.GetGlyphLabel(DesktopActionGlyph.ConfirmOrInteract) + " " + verb).Trim();
            return GameInputBindings.FormatInteractPrompt(verb);
        }
    }
}
