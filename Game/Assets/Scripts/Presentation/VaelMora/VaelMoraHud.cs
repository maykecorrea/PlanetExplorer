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
        private GlobalCosmicChatTheme.UguiChatChrome _dlgChrome, _subChrome;
        private GlobalCosmicChatTheme.UguiPortraitChrome _dlgPortraitChrome, _subPortraitChrome;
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
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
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

            // Faixa de legenda / banter — Tema Global AAA Cósmico-Obsidiana
            _subPanel = Img("SubtitlePanel", Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1300f, 88f));
            _subChrome = GlobalCosmicChatTheme.ApplyToUguiBox(_subPanel.rectTransform, _subPanel,
                accent: GlobalCosmicChatTheme.HeroAccentCyan, frameInset: -9f, framePpuMultiplier: 4.0f, compact: true);
            _subPortraitChrome = GlobalCosmicChatTheme.ApplyToUguiPortrait(transform, "SubtitlePortrait",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-592f, 150f), new Vector2(68f, 68f),
                accent: GlobalCosmicChatTheme.HeroAccentCyan, photoInset: 7f);
            _subPortrait = _subPortraitChrome.Photo;
            _subPortraitChrome.SetVisible(false);
            _subtitle = Txt("Subtitle", 25, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(36f, 150f), new Vector2(1150f, 82f));
            GlobalCosmicChatTheme.StyleUguiText(_subtitle, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

            _toast = Txt("Toast", 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 80f), FontStyle.Bold);
            _banner = Txt("Banner", 54, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1700f, 90f), FontStyle.Bold);

            // Caixa principal de diálogo / Tribunal — Tema Global AAA Cósmico-Obsidiana + Medalhão de Perfil
            _dlgPanel = Img("DialoguePanel", Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1500f, 330f));
            _dlgChrome = GlobalCosmicChatTheme.ApplyToUguiBox(_dlgPanel.rectTransform, _dlgPanel,
                accent: GlobalCosmicChatTheme.MentorAccentGold, frameInset: -12f, framePpuMultiplier: 2.9f, compact: false);
            _dlgPortraitChrome = GlobalCosmicChatTheme.ApplyToUguiPortrait(transform, "DialoguePortrait",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-628f, 198f), new Vector2(168f, 168f),
                accent: GlobalCosmicChatTheme.MentorAccentGold, photoInset: 13f);
            _dlgPortrait = _dlgPortraitChrome.Photo;
            _dlgPortraitChrome.SetVisible(false);

            _dlgSpeaker = Txt("DlgSpeaker", 29, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 320f), new Vector2(1210f, 40f), FontStyle.Bold);
            GlobalCosmicChatTheme.StyleUguiText(_dlgSpeaker, isSpeaker: true);
            _dlgDirection = Txt("DlgDirection", 20, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 284f), new Vector2(1210f, 30f), FontStyle.Italic);
            GlobalCosmicChatTheme.StyleUguiText(_dlgDirection, colorOverride: GlobalCosmicChatTheme.DirectionIceText);
            _dlgText = Txt("DlgText", 25, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 220f), new Vector2(1210f, 100f));
            GlobalCosmicChatTheme.StyleUguiText(_dlgText, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);
            for (int i = 0; i < 4; i++)
            {
                int optIdx = i;
                var opt = Txt("Option" + i, 23, TextAnchor.UpperLeft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 150f - i * 34f), new Vector2(1210f, 34f), FontStyle.Bold);
                GlobalCosmicChatTheme.StyleUguiText(opt, colorOverride: new Color(0.95f, 0.98f, 1.00f, 1f));
                var btn = opt.gameObject.AddComponent<Button>();
                btn.targetGraphic = opt;
                btn.transition = Selectable.Transition.ColorTint;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.90f, 0.55f, 1f);
                cb.pressedColor = new Color(0.75f, 0.95f, 1f, 1f);
                cb.selectedColor = cb.highlightedColor;
                btn.colors = cb;
                btn.onClick.AddListener(() => OnDialogueOptionClicked?.Invoke(optIdx));
                opt.raycastTarget = false;
                _options.Add(opt);
            }
            _timerFill = Img("TribunalTimer", new Color(1f, 0.78f, 0.34f, 0.94f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1460f, 8f));
            _lockBar = Img("ProgressBar", new Color(1f, 0.9f, 0.5f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(420f, 14f));
            _lockText = Txt("ProgressLabel", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(900f, 30f));
            _pause = Txt("TacticalPause", 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1200f, 80f), FontStyle.Bold);
            HideDialogue(); ShowSubtitle(null, null); ShowPrompt(null); SetPause(false, ""); SetProgress(-1f, null);
            _toast.text = ""; _banner.text = "";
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
        private Image _dlgHintBg;
        private Image _dlgAccent;
        private GameObject _toastFrameRoot;
        private bool _unifiedHudOffsetApplied;
        private Canvas _underwaterCanvas;
        public bool SuppressLegacyPrompt { get; set; }

        public Canvas HudCanvas => _canvas;
        public Canvas UnderwaterCanvas => _underwaterCanvas;
        public RectTransform DialoguePanelRect => _dlgPanel != null ? _dlgPanel.rectTransform : null;
        public bool IsUnifiedHudMode => _unifiedHudOffsetApplied;

        public const float UnifiedDialogueBottomY = 208f;
        public const float UnifiedDialogueHeight = 236f;
        public const float UnifiedDialogueOptionsHeight = 296f;
        public const float UnifiedDialogueWidth = 1360f;

        /// <summary>
        /// Oculta a barrinha verde provisória e os textos soltos do topo quando o HUD AAA unificado
        /// (cartão do herói/party, barras líquidas, barra de skills, minimapa e dock lateral) está ativo,
        /// promove o Canvas para ScreenSpaceOverlay acima do HUD inferior (sortingOrder 125 > 100)
        /// e posiciona a caixa de diálogo/legendas/prompt com folga limpa acima da barra de vitais/skills.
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
                // ScreenSpaceOverlay garante que diálogos/prompts nunca fiquem ATRÁS do _unifiedHudCanvas (Overlay 100)
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.worldCamera = null;
                _canvas.sortingOrder = 125;
            }

            // Mantém a vinheta subaquática ATRÁS do HUD unificado (sortingOrder 80 < 100) para nunca lavar barras/ícones/minimapa
            if (_underwater != null && _underwaterCanvas == null)
            {
                var uwGo = new GameObject("VaelMora_UnderwaterTint");
                _underwaterCanvas = uwGo.AddComponent<Canvas>();
                _underwaterCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _underwaterCanvas.sortingOrder = 80;
                var uwScaler = uwGo.AddComponent<CanvasScaler>();
                uwScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                uwScaler.referenceResolution = new Vector2(1920f, 1080f);
                uwScaler.matchWidthOrHeight = 0.5f;
                var uwRt = _underwater.rectTransform;
                uwRt.SetParent(uwGo.transform, false);
                uwRt.anchorMin = Vector2.zero;
                uwRt.anchorMax = Vector2.one;
                uwRt.offsetMin = Vector2.zero;
                uwRt.offsetMax = Vector2.zero;
            }

            if (!_unifiedHudOffsetApplied)
            {
                _unifiedHudOffsetApplied = true;
                float panelCenterY = UnifiedDialogueBottomY + UnifiedDialogueHeight * 0.5f;
                float panelTopY = UnifiedDialogueBottomY + UnifiedDialogueHeight;

                if (_dlgPanel != null)
                {
                    // Mantém o Graphic pai 100% transparente — todo o corpo AAA vem de GlobalChat_BodyBg + CosmicFrameArt + TopCrestAAA
                    _dlgPanel.sprite = null;
                    _dlgPanel.color = new Color(0f, 0f, 0f, 0f);
                    SetRect(_dlgPanel.rectTransform, new Vector2(0f, panelCenterY), new Vector2(UnifiedDialogueWidth, UnifiedDialogueHeight));
                }

                if (_dlgAccent == null)
                {
                    _dlgAccent = Img("DialogueSpeakerDivider", new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.85f),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(92f, panelTopY - 52f), new Vector2(1080f, 2f));
                    _dlgAccent.sprite = GlobalCosmicChatTheme.DividerGradientSprite;
                    _dlgAccent.enabled = _dlgPanel != null && _dlgPanel.enabled;
                }

                if (_dlgPortraitChrome?.Container != null)
                    SetRect(_dlgPortraitChrome.Container, new Vector2(-562f, panelCenterY), new Vector2(158f, 158f));

                if (_dlgSpeaker != null)
                {
                    _dlgSpeaker.fontSize = 27;
                    _dlgSpeaker.color = GlobalCosmicChatTheme.SpeakerGoldText;
                    SetRect(_dlgSpeaker.rectTransform, new Vector2(92f, panelTopY - 32f), new Vector2(1100f, 36f));
                }
                if (_dlgDirection != null)
                {
                    _dlgDirection.fontSize = 19;
                    _dlgDirection.color = GlobalCosmicChatTheme.DirectionIceText;
                    SetRect(_dlgDirection.rectTransform, new Vector2(92f, panelTopY - 64f), new Vector2(1100f, 28f));
                }
                if (_dlgText != null)
                {
                    _dlgText.fontSize = 24;
                    _dlgText.color = GlobalCosmicChatTheme.BodyWhiteText;
                    SetRect(_dlgText.rectTransform, new Vector2(92f, panelCenterY - 10f), new Vector2(1100f, 108f));
                }
                for (int i = 0; i < _options.Count; i++)
                {
                    if (_options[i] == null) continue;
                    _options[i].fontSize = 22;
                    SetRect(_options[i].rectTransform, new Vector2(92f, panelCenterY - 6f - i * 28f), new Vector2(1100f, 28f));
                }
                if (_timerFill != null)
                    SetRect(_timerFill.rectTransform, new Vector2(0f, UnifiedDialogueBottomY + 10f), new Vector2(UnifiedDialogueWidth - 52f, 6f));

                if (_subPanel != null) SetRect(_subPanel.rectTransform, new Vector2(0f, 250f), new Vector2(1240f, 82f));
                if (_subPortraitChrome?.Container != null) SetRect(_subPortraitChrome.Container, new Vector2(-566f, 250f), new Vector2(64f, 64f));
                if (_subtitle != null) SetRect(_subtitle.rectTransform, new Vector2(32f, 250f), new Vector2(1110f, 76f));
                if (_prompt != null) SetRect(_prompt.rectTransform, new Vector2(0f, 306f), new Vector2(1200f, 44f));

                // Toast com a mesma moldura oficial TexBanner da Fase 1 (sem texto solto flutuando no topo)
                if (_toastFrameRoot == null && _toast != null)
                {
                    _toastFrameRoot = HudUiKit.CreateFramedRect(transform, "UnifiedToastBanner",
                        new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(0f, -148f), new Vector2(700f, 118f), HudUiKit.TexBanner);
                    HudUiKit.ApplyCombatUiAlpha(_toastFrameRoot);
                    var inner = HudUiKit.CreateInsetHost(_toastFrameRoot.transform, "ToastInner", HudUiKit.InsetBanner);
                    _toast.transform.SetParent(inner, false);
                    var trt = _toast.rectTransform;
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = Vector2.zero;
                    trt.offsetMax = Vector2.zero;
                    _toast.fontSize = 18;
                    _toast.resizeTextForBestFit = true;
                    _toast.resizeTextMinSize = 13;
                    _toast.resizeTextMaxSize = 18;
                    _toast.color = new Color(0.45f, 0.96f, 1f);
                    HudUiKit.ApplyTopCenterSafeArea((RectTransform)_toastFrameRoot.transform, 700f, 118f, -148f);
                    _toastFrameRoot.SetActive(!string.IsNullOrEmpty(_toast.text));
                }

                if (_dlgHint == null)
                {
                    _dlgHintBg = Img("DlgContinueHintPill", new Color(0.03f, 0.06f, 0.11f, 0.88f),
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(UnifiedDialogueWidth * 0.5f - 186f, UnifiedDialogueBottomY + 28f), new Vector2(316f, 30f));
                    _dlgHintBg.sprite = GlobalCosmicChatTheme.RoundedSprite;
                    _dlgHintBg.type = Image.Type.Sliced;
                    _dlgHintBg.enabled = false;
                    var pillRim = GlobalCosmicChatTheme.CreateSlicedLayer(_dlgHintBg.rectTransform, "HintPillRim",
                        GlobalCosmicChatTheme.HollowBorderSprite, new Color(0.95f, 0.78f, 0.38f, 0.72f), -1f);
                    pillRim.raycastTarget = false;

                    _dlgHint = Txt("DlgContinueHint", 15, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(UnifiedDialogueWidth * 0.5f - 186f, UnifiedDialogueBottomY + 28f), new Vector2(304f, 28f), FontStyle.Bold);
                    var tf = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
                    if (tf != null) _dlgHint.font = tf;
                    GlobalCosmicChatTheme.StyleUguiText(_dlgHint, isHint: true);
                    _dlgHint.color = new Color(0.94f, 0.96f, 1.00f, 0.96f);
                    _dlgHint.text = "";
                }
            }
        }

        private static void SetRect(RectTransform rt, Vector2 pos, Vector2 size)
        {
            if (rt == null) return;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public void SetZone(string z) => _zone.text = z ?? "";
        public void SetObjective(string o) => _objective.text = o ?? "";
        public void SetStatus(string s) => _status.text = s ?? "";
        public void SetHp(float f01) { _hpFill.rectTransform.sizeDelta = new Vector2(416f * Mathf.Clamp01(f01), 18f); _hpFill.color = f01 > 0.3f ? new Color(0.35f, 0.95f, 0.55f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f); }
        public void ShowPrompt(string p) { _prompt.text = SuppressLegacyPrompt ? "" : (p ?? ""); }
        private static PlanetDiscover.Backend.GameSession ResolveActiveSession()
        {
            if (VaelMoraSceneRuntimeController.Instance != null && VaelMoraSceneRuntimeController.Instance.Session != null)
                return VaelMoraSceneRuntimeController.Instance.Session;
            return PlanetDiscover.Presentation.KharDunSceneRuntimeController.SharedPhase1Session;
        }

        private static bool IsHeroSpeakerName(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker)) return false;
            var session = ResolveActiveSession();
            if (session != null)
            {
                string customName = session.PlayerSquad != null && session.PlayerSquad.Count > 0 && session.PlayerSquad[0] != null
                    ? session.PlayerSquad[0].Name
                    : null;
                if (!string.IsNullOrWhiteSpace(customName) &&
                    string.Equals(speaker.Trim(), customName.Trim(), System.StringComparison.OrdinalIgnoreCase))
                    return true;
                string profileName = session.Avatar != null ? session.Avatar.DisplayName : null;
                if (!string.IsNullOrWhiteSpace(profileName) &&
                    string.Equals(speaker.Trim(), profileName.Trim(), System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return speaker.IndexOf("Kael", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   speaker.IndexOf("Aelira", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   speaker.IndexOf("Herói", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   speaker.IndexOf("Hero", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   speaker.IndexOf("Portador", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   speaker.IndexOf("Bearer", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Texture2D LoadDialogueSilhouetteOrPortrait(string speaker, bool isHeroSpeaker)
        {
            var session = ResolveActiveSession();
            if (isHeroSpeaker)
            {
                Texture2D heroCut = null;
                if (session != null && session.Journey != null && !string.IsNullOrWhiteSpace(session.Journey.HeroPortraitId))
                {
                    bool isFemale = session.Avatar != null && session.Avatar.IsFemale;
                    heroCut = CharacterPortraitView.LoadPreferredPlayer(session.Journey.HeroPortraitId, isFemale);
                }
                if (heroCut == null)
                    heroCut = CharacterPortraitView.LoadPreferred("hero");
                if (heroCut != null) return heroCut;
            }
            return CharacterPortraitView.LoadForDialogueSpeaker(null, speaker, fallbackToHero: isHeroSpeaker);
        }

        public void ShowSubtitle(string speaker, string text)
        {
            bool on = !string.IsNullOrEmpty(text);
            _subPanel.enabled = on;
            _subChrome?.SetVisible(on);
            _subtitle.text = on
                ? (string.IsNullOrEmpty(speaker) ? text : $"<color=#FFD96A><b>{speaker}:</b></color> {text}")
                : "";
            _subtitle.supportRichText = true;
            if (_subPortrait != null)
            {
                Texture2D tex = on && !string.IsNullOrWhiteSpace(speaker)
                    ? LoadDialogueSilhouetteOrPortrait(speaker, IsHeroSpeakerName(speaker))
                    : null;
                _subPortraitChrome?.SetVisible(tex != null);
                if (tex != null) CharacterPortraitView.ApplyUnstretched(_subPortrait, tex);
            }
        }
        public void Toast(string msg, float seconds = 3.5f)
        {
            _toast.text = msg ?? "";
            _toastT = string.IsNullOrEmpty(msg) ? 0f : seconds;
            if (_toastFrameRoot != null) _toastFrameRoot.SetActive(!string.IsNullOrEmpty(msg));
        }
        public void Banner(string msg, float seconds = 3f)
        {
            if (_banner != null)
            {
                var titleFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
                if (titleFont != null) _banner.font = titleFont;
                _banner.text = msg ?? "";
            }
            _bannerT = seconds;
        }
        public void SetPause(bool on, string label) { _pause.text = on ? label : ""; }
        public void SetUnderwater(float a)
        {
            if (_underwater == null) return;
            var c = _underwater.color;
            c.a = Mathf.Clamp01(a) * 0.42f;
            _underwater.color = c;
            if (_underwaterCanvas != null) _underwaterCanvas.enabled = c.a > 0.005f;
        }
        private void OnDestroy()
        {
            if (_underwaterCanvas != null)
            {
                if (Application.isPlaying) Destroy(_underwaterCanvas.gameObject);
                else DestroyImmediate(_underwaterCanvas.gameObject);
                _underwaterCanvas = null;
            }
        }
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
            _dlgChrome?.SetVisible(true);
            bool hasSpeaker = !string.IsNullOrWhiteSpace(speaker);
            bool hasSpokenText = !string.IsNullOrWhiteSpace(text);
            bool stageOnly = !hasSpeaker && !hasSpokenText && !string.IsNullOrWhiteSpace(direction);

            bool isHeroSpeaker = IsHeroSpeakerName(speaker);
            Color accent = !hasSpeaker
                ? GlobalCosmicChatTheme.MentorAccentGold
                : (isHeroSpeaker ? GlobalCosmicChatTheme.HeroAccentCyan : GlobalCosmicChatTheme.MentorAccentGold);
            _dlgChrome?.SetAccent(accent);
            _dlgPortraitChrome?.SetAccent(accent);
            var titleFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
            var bodyFont = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (_dlgSpeaker != null)
            {
                if (titleFont != null) _dlgSpeaker.font = titleFont;
                _dlgSpeaker.color = isHeroSpeaker ? GlobalCosmicChatTheme.SpeakerCyanText : GlobalCosmicChatTheme.SpeakerGoldText;
            }
            if (_dlgDirection != null && bodyFont != null)
                _dlgDirection.font = bodyFont;
            if (_dlgText != null && bodyFont != null)
                _dlgText.font = bodyFont;
            if (_dlgAccent != null)
            {
                _dlgAccent.enabled = hasSpeaker || stageOnly;
                _dlgAccent.color = new Color(accent.r, accent.g, accent.b, stageOnly ? 0.65f : 0.85f);
            }

            _dlgSpeaker.text = hasSpeaker
                ? speaker.ToUpperInvariant()
                : (stageOnly ? PlanetDiscover.Core.LocalizationCatalog.T("✦ CRÔNICA · VAEL-MORA ✦", "✦ CHRONICLE · VAEL-MORA ✦", GameSettingsManager.CurrentLanguage) : "");
            _dlgDirection.text = string.IsNullOrEmpty(direction) ? "" : (stageOnly ? direction : "(" + direction + ")");
            _dlgText.text = text ?? "";

            bool portraitShown = false;
            if (_dlgPortrait != null)
            {
                Texture2D tex = hasSpeaker
                    ? LoadDialogueSilhouetteOrPortrait(speaker, isHeroSpeaker)
                    : null;
                portraitShown = tex != null;
                _dlgPortraitChrome?.SetVisible(portraitShown);
                if (portraitShown) CharacterPortraitView.ApplyUnstretched(_dlgPortrait, tex);
            }

            bool hasOptions = options != null && options.Count > 0;
            if (_unifiedHudOffsetApplied && _dlgDirection != null && _dlgText != null)
            {
                float panelHeight = hasOptions ? UnifiedDialogueOptionsHeight : UnifiedDialogueHeight;
                float panelCenterY = UnifiedDialogueBottomY + panelHeight * 0.5f;
                float panelTopY = UnifiedDialogueBottomY + panelHeight;
                if (_dlgPanel != null)
                    SetRect(_dlgPanel.rectTransform, new Vector2(0f, panelCenterY), new Vector2(UnifiedDialogueWidth, panelHeight));
                if (_dlgPortraitChrome?.Container != null)
                    SetRect(_dlgPortraitChrome.Container, new Vector2(-562f, panelCenterY), new Vector2(158f, 158f));

                if (stageOnly)
                {
                    if (_dlgSpeaker != null)
                    {
                        _dlgSpeaker.alignment = TextAnchor.MiddleCenter;
                        _dlgSpeaker.fontSize = 18;
                        _dlgSpeaker.color = new Color(0.95f, 0.82f, 0.48f, 0.96f);
                        SetRect(_dlgSpeaker.rectTransform, new Vector2(0f, panelTopY - 40f), new Vector2(680f, 28f));
                    }
                    if (_dlgAccent != null)
                        SetRect(_dlgAccent.rectTransform, new Vector2(0f, panelTopY - 58f), new Vector2(460f, 2f));
                    _dlgDirection.alignment = TextAnchor.MiddleCenter;
                    _dlgDirection.fontSize = 23;
                    _dlgDirection.fontStyle = FontStyle.Italic;
                    _dlgDirection.color = new Color(0.95f, 0.97f, 1.00f, 0.98f);
                    SetRect(_dlgDirection.rectTransform, new Vector2(0f, panelCenterY - 6f), new Vector2(UnifiedDialogueWidth - 150f, 118f));
                }
                else
                {
                    float textX = portraitShown ? 92f : 0f;
                    float textW = portraitShown ? 1090f : (UnifiedDialogueWidth - 104f);
                    if (_dlgSpeaker != null)
                    {
                        _dlgSpeaker.alignment = TextAnchor.UpperLeft;
                        _dlgSpeaker.fontSize = 27;
                        SetRect(_dlgSpeaker.rectTransform, new Vector2(textX, panelTopY - 34f), new Vector2(textW, 36f));
                    }
                    if (_dlgAccent != null) SetRect(_dlgAccent.rectTransform, new Vector2(textX, panelTopY - 56f), new Vector2(textW, 2f));
                    _dlgDirection.alignment = TextAnchor.UpperLeft;
                    _dlgDirection.fontSize = 19;
                    _dlgDirection.color = GlobalCosmicChatTheme.DirectionIceText;
                    SetRect(_dlgDirection.rectTransform, new Vector2(textX, panelTopY - 66f), new Vector2(textW, 28f));
                    if (hasOptions)
                    {
                        SetRect(_dlgText.rectTransform, new Vector2(textX, panelTopY - 118f), new Vector2(textW, 82f));
                        for (int i = 0; i < _options.Count; i++)
                        {
                            if (_options[i] == null) continue;
                            SetRect(_options[i].rectTransform, new Vector2(textX, panelTopY - 174f - i * 28f), new Vector2(textW, 28f));
                        }
                    }
                    else
                    {
                        SetRect(_dlgText.rectTransform, new Vector2(textX, panelCenterY - 10f), new Vector2(textW, 108f));
                        for (int i = 0; i < _options.Count; i++)
                        {
                            if (_options[i] == null) continue;
                            SetRect(_options[i].rectTransform, new Vector2(textX, panelCenterY - 6f - i * 28f), new Vector2(textW, 28f));
                        }
                    }
                }
            }

            for (int i = 0; i < _options.Count; i++)
            {
                bool activeOpt = hasOptions && i < options.Count;
                _options[i].text = activeOpt ? $"[{i + 1}] {options[i]}" : "";
                _options[i].raycastTarget = activeOpt;
            }
            if (_dlgHint != null)
            {
                _dlgHint.text = hasOptions
                    ? PlanetDiscover.Core.LocalizationCatalog.T("Escolha [1–4]", "Choose [1–4]", GameSettingsManager.CurrentLanguage)
                    : PlanetDiscover.Core.LocalizationCatalog.T("[F / Espaço / Clique] Continuar", "[F / Space / Click] Continue", GameSettingsManager.CurrentLanguage);
                if (_dlgHintBg != null) _dlgHintBg.enabled = true;
            }
            _timerFill.enabled = timer01 >= 0f;
            if (timer01 >= 0f)
            {
                float maxW = _unifiedHudOffsetApplied ? (UnifiedDialogueWidth - 52f) : 1460f;
                _timerFill.rectTransform.sizeDelta = new Vector2(maxW * Mathf.Clamp01(timer01), _unifiedHudOffsetApplied ? 6f : 8f);
                _timerFill.color = timer01 > 0.35f ? new Color(1f, 0.78f, 0.34f, 0.94f) : new Color(1f, 0.32f, 0.30f, 0.96f);
            }
        }

        public System.Action<int> OnDialogueOptionClicked;

        public void HideDialogue()
        {
            _dlgPanel.enabled = false; _timerFill.enabled = false;
            _dlgChrome?.SetVisible(false);
            if (_dlgAccent != null) _dlgAccent.enabled = false;
            if (_dlgHintBg != null) _dlgHintBg.enabled = false;
            _dlgPortraitChrome?.SetVisible(false);
            _dlgSpeaker.text = _dlgDirection.text = _dlgText.text = "";
            if (_dlgHint != null) _dlgHint.text = "";
            foreach (var o in _options) { o.text = ""; o.raycastTarget = false; }
        }

        /// <summary>Flash radial (~180 ms) da Alternância Temporal: cresce do centro e some.</summary>
        public void RadialFlash(Color c, float seconds = 0.18f) { _flashColor = c; _flashDur = seconds; _flashT = seconds; }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            if (_dlgPanel != null && _dlgPanel.enabled) _dlgChrome?.TickPulse(now);
            if (_subPanel != null && _subPanel.enabled) _subChrome?.TickPulse(now);
            if (_toastT > 0f)
            {
                _toastT -= dt;
                if (_toastT <= 0f)
                {
                    _toast.text = "";
                    if (_toastFrameRoot != null) _toastFrameRoot.SetActive(false);
                }
            }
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
