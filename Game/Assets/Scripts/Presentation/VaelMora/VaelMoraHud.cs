using System.Collections.Generic;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD de Vael-Mora (uGUI em Screen Space - Camera, para sair também nas capturas por câmera).
    /// Diálogo/banter não bloqueante, prompts, opções com cronômetro (Tribunal), flash radial da troca de tempo, pausa tática.
    /// </summary>
    public sealed class VaelMoraHud : MonoBehaviour
    {
        private Canvas _canvas;
        private Font _font;
        private Text _zone, _objective, _status, _prompt, _subtitle, _toast, _banner, _dlgSpeaker, _dlgDirection, _dlgText, _pause;
        private readonly List<Text> _options = new List<Text>();
        private Image _hpBack, _hpFill, _timerFill, _flash, _underwater, _dlgPanel, _subPanel, _lockBar;
        private RawImage _dlgPortrait, _subPortrait;
        private RectTransform _flashRt;
        private float _toastT, _bannerT, _flashT, _flashDur;
        private Color _flashColor;
        private Text _lockText;

        public static VaelMoraHud Create(Camera cam)
        {
            var go = new GameObject("VaelMora_HUD");
            var hud = go.AddComponent<VaelMoraHud>();
            hud.Build(cam);
            return hud;
        }

        private void Build(Camera cam)
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = cam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = 0.5f;
            _canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _underwater = Img("UnderwaterTint", new Color(0.02f, 0.35f, 0.25f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _underwater.sprite = RadialSprite(false);
            _flash = Img("TimeShiftRadialFlash", new Color(1f, 1f, 1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2600f, 2600f));
            _flash.sprite = RadialSprite(true);
            _flashRt = _flash.rectTransform;

            _zone = Txt("Zone", 30, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(900f, 44f), FontStyle.Bold);
            _objective = Txt("Objective", 22, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -76f), new Vector2(900f, 80f));
            _status = Txt("Status", 22, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(900f, 140f));
            _hpBack = Img("HpBack", new Color(0f, 0f, 0f, 0.55f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(420f, 22f));
            _hpFill = Img("HpFill", new Color(0.35f, 0.95f, 0.55f, 0.95f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 42f), new Vector2(416f, 18f));
            _hpFill.rectTransform.pivot = new Vector2(0f, 0f);
            _hpBack.rectTransform.pivot = new Vector2(0f, 0f);

            _prompt = Txt("Prompt", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(1200f, 44f), FontStyle.Bold);
            _subPanel = Img("SubtitlePanel", new Color(0f, 0f, 0f, 0.45f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1300f, 84f));
            _subPortrait = MakePortrait("SubtitlePortrait", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-598f, 150f), new Vector2(68f, 68f));
            _subtitle = Txt("Subtitle", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(34f, 150f), new Vector2(1180f, 84f));
            _toast = Txt("Toast", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 80f), FontStyle.Bold);
            _banner = Txt("Banner", 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1700f, 90f), FontStyle.Bold);

            _dlgPanel = Img("DialoguePanel", new Color(0.02f, 0.05f, 0.06f, 0.82f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1500f, 330f));
            _dlgPortrait = MakePortrait("DialoguePortrait", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-628f, 198f), new Vector2(188f, 188f));
            _dlgSpeaker = Txt("DlgSpeaker", 30, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 320f), new Vector2(1210f, 40f), FontStyle.Bold);
            _dlgDirection = Txt("DlgDirection", 20, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 284f), new Vector2(1210f, 30f), FontStyle.Italic);
            _dlgText = Txt("DlgText", 26, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 220f), new Vector2(1210f, 100f));
            for (int i = 0; i < 4; i++)
                _options.Add(Txt("Option" + i, 24, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 150f - i * 34f), new Vector2(1210f, 34f)));
            _timerFill = Img("TribunalTimer", new Color(1f, 0.75f, 0.3f, 0.9f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1460f, 8f));
            _lockBar = Img("ProgressBar", new Color(1f, 0.9f, 0.5f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(420f, 14f));
            _lockText = Txt("ProgressLabel", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(900f, 30f));
            _pause = Txt("TacticalPause", 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1200f, 80f), FontStyle.Bold);
            HideDialogue(); ShowSubtitle(null, null); ShowPrompt(null); SetPause(false, ""); SetProgress(-1f, null);
            _toast.text = ""; _banner.text = "";
        }

        private RawImage MakePortrait(string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var raw = go.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;
            raw.enabled = false;
            return raw;
        }

        private Image Img(string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            if (aMin == Vector2.zero && aMax == Vector2.one) { rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
            var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
            return img;
        }

        private Text Txt(string name, int size, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 box, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = size; t.alignment = anchor; t.fontStyle = style; t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        private static Sprite RadialSprite(bool ring)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = ring ? "VM_RadialFlash" : "VM_Vignette" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = ring ? Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) : Mathf.Clamp01((r - 0.45f) / 0.65f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // ------------------------------------------------------------ API
        private Text _dlgHint;
        private bool _unifiedHudOffsetApplied;

        /// <summary>
        /// Oculta a barrinha verde provisória e os textos soltos do topo quando o HUD AAA unificado
        /// (cartão do herói/party, barras líquidas, barra de skills, minimapa e dock lateral) está ativo,
        /// e sobe a caixa de diálogo/legendas/prompt acima da barra inferior de skills para nunca sobrepor.
        /// </summary>
        public void EnableUnifiedHudMode()
        {
            if (_hpBack != null) _hpBack.gameObject.SetActive(false);
            if (_hpFill != null) _hpFill.gameObject.SetActive(false);
            if (_zone != null) _zone.gameObject.SetActive(false);
            if (_objective != null) _objective.gameObject.SetActive(false);
            if (_status != null) _status.gameObject.SetActive(false);

            if (_canvas != null)
            {
                // Mantém diálogos, prompts e alertas acima da barra de vitais/skills (sortingOrder 100)
                _canvas.sortingOrder = 120;
            }

            if (!_unifiedHudOffsetApplied)
            {
                _unifiedHudOffsetApplied = true;
                const float lift = 185f;
                LiftY(_dlgPanel, lift);
                LiftY(_dlgPortrait, lift);
                LiftY(_dlgSpeaker, lift);
                LiftY(_dlgDirection, lift);
                LiftY(_dlgText, lift);
                LiftY(_timerFill, lift);
                for (int i = 0; i < _options.Count; i++) LiftY(_options[i], lift);
                LiftY(_subPanel, 95f);
                LiftY(_subPortrait, 95f);
                LiftY(_subtitle, 95f);
                LiftY(_prompt, 45f);

                if (_dlgHint == null)
                {
                    _dlgHint = Txt("DlgContinueHint", 17, TextAnchor.LowerRight, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 36f + lift), new Vector2(1440f, 28f), FontStyle.Italic);
                    _dlgHint.color = new Color(0.68f, 0.88f, 1.00f, 0.85f);
                    _dlgHint.text = "";
                }
            }
        }

        private static void LiftY(Graphic g, float dy)
        {
            if (g == null) return;
            var rt = g.rectTransform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y + dy);
        }

        public void SetZone(string z) => _zone.text = z ?? "";
        public void SetObjective(string o) => _objective.text = o ?? "";
        public void SetStatus(string s) => _status.text = s ?? "";
        public void SetHp(float f01) { _hpFill.rectTransform.sizeDelta = new Vector2(416f * Mathf.Clamp01(f01), 18f); _hpFill.color = f01 > 0.3f ? new Color(0.35f, 0.95f, 0.55f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f); }
        public void ShowPrompt(string p) { _prompt.text = p ?? ""; }
        public void ShowSubtitle(string speaker, string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            _subPanel.enabled = on;
            _subtitle.text = on ? (string.IsNullOrEmpty(speaker) ? text : $"<b>{speaker}:</b> {text}") : "";
            _subtitle.supportRichText = true;
            if (_subPortrait != null)
            {
                Texture2D tex = on && !string.IsNullOrWhiteSpace(speaker)
                    ? CharacterPortraitView.LoadForDialogueSpeaker(null, speaker, fallbackToHero: true)
                    : null;
                _subPortrait.enabled = tex != null;
                if (tex != null) CharacterPortraitView.ApplyUnstretched(_subPortrait, tex);
            }
        }
        public void Toast(string msg, float seconds = 3.5f) { _toast.text = msg ?? ""; _toastT = seconds; }
        public void Banner(string msg, float seconds = 3f) { _banner.text = msg ?? ""; _bannerT = seconds; }
        public void SetPause(bool on, string label) { _pause.text = on ? label : ""; }
        public void SetUnderwater(float a) { var c = _underwater.color; c.a = Mathf.Clamp01(a) * 0.55f; _underwater.color = c; }
        public void SetProgress(float f01, string label)
        {
            bool on = f01 >= 0f;
            _lockBar.enabled = on; _lockText.text = on ? (label ?? "") : "";
            if (on) _lockBar.rectTransform.sizeDelta = new Vector2(420f * Mathf.Clamp01(f01), 14f);
        }

        public bool DialogueVisible => _dlgPanel.enabled;

        public void ShowDialogue(string speaker, string direction, string text, IList<string> options, float timer01)
        {
            _dlgPanel.enabled = true;
            _dlgSpeaker.text = speaker ?? "";
            _dlgDirection.text = string.IsNullOrEmpty(direction) ? "" : "(" + direction + ")";
            _dlgText.text = text ?? "";
            if (_dlgPortrait != null)
            {
                Texture2D tex = !string.IsNullOrWhiteSpace(speaker)
                    ? CharacterPortraitView.LoadForDialogueSpeaker(null, speaker, fallbackToHero: true)
                    : null;
                _dlgPortrait.enabled = tex != null;
                if (tex != null) CharacterPortraitView.ApplyUnstretched(_dlgPortrait, tex);
            }
            bool hasOptions = options != null && options.Count > 0;
            for (int i = 0; i < _options.Count; i++)
                _options[i].text = hasOptions && i < options.Count ? $"[{i + 1}] {options[i]}" : "";
            if (_dlgHint != null)
            {
                _dlgHint.text = hasOptions
                    ? PlanetDiscover.Core.LocalizationCatalog.T("Escolha [1–4]", "Choose [1–4]", GameSettingsManager.CurrentLanguage)
                    : PlanetDiscover.Core.LocalizationCatalog.T("[F / Espaço / Clique] Continuar", "[F / Space / Click] Continue", GameSettingsManager.CurrentLanguage);
            }
            _timerFill.enabled = timer01 >= 0f;
            if (timer01 >= 0f)
            {
                _timerFill.rectTransform.sizeDelta = new Vector2(1460f * Mathf.Clamp01(timer01), 8f);
                _timerFill.color = timer01 > 0.35f ? new Color(1f, 0.75f, 0.3f, 0.9f) : new Color(1f, 0.3f, 0.25f, 0.95f);
            }
        }

        public void HideDialogue()
        {
            _dlgPanel.enabled = false; _timerFill.enabled = false;
            if (_dlgPortrait != null) _dlgPortrait.enabled = false;
            _dlgSpeaker.text = _dlgDirection.text = _dlgText.text = "";
            if (_dlgHint != null) _dlgHint.text = "";
            foreach (var o in _options) o.text = "";
        }

        /// <summary>Flash radial (~180 ms) da Alternância Temporal: cresce do centro e some.</summary>
        public void RadialFlash(Color c, float seconds = 0.18f) { _flashColor = c; _flashDur = seconds; _flashT = seconds; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_toastT > 0f) { _toastT -= dt; if (_toastT <= 0f) _toast.text = ""; }
            if (_bannerT > 0f) { _bannerT -= dt; if (_bannerT <= 0f) _banner.text = ""; }
            if (_flashT > 0f)
            {
                _flashT -= dt;
                float k = 1f - Mathf.Clamp01(_flashT / Mathf.Max(0.01f, _flashDur));
                _flashRt.localScale = Vector3.one * Mathf.Lerp(0.05f, 1.6f, k);
                var c = _flashColor; c.a = Mathf.Sin(k * Mathf.PI) * 0.9f; _flash.color = c;
            }
            else if (_flash.color.a > 0f) _flash.color = new Color(1f, 1f, 1f, 0f);
        }
    }
}
