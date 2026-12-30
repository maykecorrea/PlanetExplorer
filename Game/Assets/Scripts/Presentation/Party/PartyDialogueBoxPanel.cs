using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Caixa de diálogo cinematográfica (Diablo IV): faixas de cinema, caixa com a moldura bg_dialogue_box,
    /// retrato 3D vivo SEM moldura de quem fala (Valerius à esquerda, herói à direita, narrador sem retrato), placa com o nome
    /// e texto em máquina de escrever. Clique/F/Enter completa a fala e depois avança; Q aciona atalho rápido; Esc pula o diálogo.
    /// O input do herói fica pausado e o cursor aparece (PartyUiInputGate).
    /// </summary>
    public sealed class PartyDialogueBoxPanel : MonoBehaviour
    {
        public const float CharsPerSecond = 52f;
        public const int SortingOrder = 270;

        private const string BannerActiveResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active";
        private const string BannerIdleResourcePath = "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_idle";
        private static readonly Vector4 BannerSliceBorder = new Vector4(58f, 20f, 58f, 20f);
        // Banner textures are 768x220; dividing by 5.5 keeps the beveled hex caps unstretched at height 40.
        private const float BannerPpuMultiplier = 5.5f;
        private static readonly Color QuickActionGoldText = new Color(0.965f, 0.875f, 0.667f, 1f); // #F6DFAA
        private static readonly Color QuickActionKeycapBg = new Color(0.06f, 0.07f, 0.11f, 0.96f);
        private static readonly Color QuickActionKeycapBorder = new Color(0.847f, 0.706f, 0.424f, 0.92f);
        private const string QuickActionKeyLabel = "Q";

        private const float ActionRowBottomY = 14f;
        private const float HintsCenteredWidth = 560f;
        private const float HintsCompactWidth = 396f;
        private const float HintsCompactOffsetX = -136f; // -334..+62 (20px clear of PortraitLeft at -354)
        private const float QuickActionWidth = 252f;
        private const float QuickActionHeight = 40f;
        private const float QuickActionOffsetX = 204f; // +78..+330 (16px gap from Hints, 24px clear of PortraitRight at +354)
        private const float BodyBottomPadDefault = 58f;
        private const float BodyBottomPadWithQuickAction = 62f;

        private static Sprite _cachedBannerActiveSprite;
        private static Sprite _cachedBannerIdleSprite;
        private static Font _cachedCjkFont;
        private static Font _cachedArabicFont;

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }
        public bool IsTyping => _visibleChars < _fullText.Length;
        public string CurrentSpeaker { get; private set; } = "";
        public string CurrentText => _fullText;
        public bool HasQuickAction => _quickActionRt != null && _quickActionRt.gameObject.activeSelf && _onQuickAction != null;
        public string QuickActionLabel => _quickActionLabel != null ? _quickActionLabel.text : string.Empty;

        public event Action AdvanceRequested;
        public event Action SkipRequested;

        private RectTransform _root, _box, _leftPortrait, _rightPortrait, _namePlate;
        private RectTransform _quickActionRt, _quickActionContentRt, _hintClickKeycap;
        private Button _quickActionButton;
        private Image _quickActionBgImage, _quickActionIconImage;
        private Text _quickActionLabel, _quickActionKeycapLabel;
        private Action _onQuickAction;
        private Text _hintAdvanceLabel, _hintClickLabel, _hintSkipLabel;
        private RawImage _leftRaw, _rightRaw;
        private Text _nameText, _bodyText, _counterText, _leftFallback, _rightFallback;
        private GlobalCosmicChatTheme.UguiChatChrome _boxChrome;
        private Image _namePlateBorder;
        private CanvasGroup _group;
        private GameLanguage? _languageOverride;
        private GameLanguage? _appliedFontLanguage;
        private string _fullText = "";
        private float _visibleChars;
        private float _fade;
        private string _heroName = "Kael";
        private Texture _valeriusTex, _heroTex;
        private string _valeriusTexKey = "";
        private string _heroTexKey = "";

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartyDialogueCanvas", SortingOrder);
            _root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "DialogueRoot"));
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            // Clique em qualquer lugar avança (como nos RPGs de console)
            var clickCatcher = PartyUiKit.Solid(_root, "ClickCatcher", new Color(0f, 0f, 0f, 0.001f));
            clickCatcher.raycastTarget = true;
            var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(() =>
            {
                if (_hasActiveChoices) { CompleteTyping(); return; }
                AdvanceRequested?.Invoke();
            });

            // Faixas de cinema
            var top = PartyUiKit.Solid(_root, "LetterboxTop", new Color(0f, 0f, 0f, 0.86f));
            PartyUiKit.Place((RectTransform)top.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 92));
            var bottom = PartyUiKit.Solid(_root, "LetterboxBottom", new Color(0f, 0f, 0f, 0.78f));
            PartyUiKit.Place((RectTransform)bottom.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 330));

            // Caixa — Tema Global AAA Cósmico-Obsidiana (corpo preto profundo + sombra/halo CSS + moldura 9-slice)
            _box = PartyUiKit.Place(PartyUiKit.Rect(_root, "DialogueBox"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 46f), new Vector2(1180f, 236f));
            _boxChrome = GlobalCosmicChatTheme.ApplyToUguiBox(
                _box,
                existingBgImage: null,
                accent: GlobalCosmicChatTheme.MentorAccentGold,
                frameInset: -12f,
                framePpuMultiplier: 2.8f,
                compact: false,
                insertBehindChildren: false);

            var activeLang = ResolveActiveLanguage();
            Font initBodyFont = ResolveFontForLanguage(activeLang, PartyUiKit.BodyFont);
            Font initTitleFont = ResolveFontForLanguage(activeLang, PartyUiKit.TitleFont);

            _bodyText = PartyUiKit.Label(_box, "Body", "", initBodyFont, 25, GlobalCosmicChatTheme.BodyWhiteText, TextAnchor.UpperLeft);
            // falas longas (a 1ª de Valerius tem ~230 caracteres) encolhem em vez de cortar; o resto invisível do
            // typewriter entra na medida, então o tamanho não "pula" enquanto digita
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 17;
            _bodyText.resizeTextMaxSize = 25;
            PartyUiKit.Stretch((RectTransform)_bodyText.transform, 250, 58, 250, 46);
            _bodyText.lineSpacing = 1.12f;
            GlobalCosmicChatTheme.StyleUguiText(_bodyText, isSpeaker: false, isHint: false, colorOverride: GlobalCosmicChatTheme.BodyWhiteText);

            _counterText = PartyUiKit.Label(_box, "Counter", "", initBodyFont, 15, GlobalCosmicChatTheme.HintIceText, TextAnchor.MiddleRight);
            PartyUiKit.Place((RectTransform)_counterText.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -18), new Vector2(120, 26));
            GlobalCosmicChatTheme.StyleUguiText(_counterText, isSpeaker: false, isHint: true);

            // Dicas de tecla (pd-frame-keycap)
            var hints = PartyUiKit.Place(PartyUiKit.Rect(_box, "Hints"), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, ActionRowBottomY), new Vector2(HintsCenteredWidth, 40f));
            _hintsRt = hints;
            var hl = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = false; hl.childControlHeight = false;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            PartyUiKit.Keycap(hints, "F", 34f);
            _hintAdvanceLabel = HintLabel(hints, AureaNexoLocalizationCatalog.GetDialogueAdvanceLabel(activeLang), activeLang, initBodyFont);
            _hintClickKeycap = PartyUiKit.Keycap(hints, AureaNexoLocalizationCatalog.GetDialogueClickLabel(activeLang), 34f);
            _hintClickLabel = _hintClickKeycap.Find("K")?.GetComponent<Text>();
            HintLabel(hints, "  ", activeLang, initBodyFont);
            PartyUiKit.Keycap(hints, "Esc", 34f);
            _hintSkipLabel = HintLabel(hints, AureaNexoLocalizationCatalog.GetDialogueSkipLabel(activeLang), activeLang, initBodyFont);

            BuildQuickActionButton(initBodyFont);

            _leftPortrait = BuildPortrait(_box, "PortraitLeft", true, out _leftRaw, out _leftFallback);
            _rightPortrait = BuildPortrait(_box, "PortraitRight", false, out _rightRaw, out _rightFallback);

            _namePlate = PartyUiKit.Place(PartyUiKit.Rect(_box, "NamePlate"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(240f, 0f), new Vector2(380f, 52f));
            GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateShadow", GlobalCosmicChatTheme.DeepShadowSprite, new Color(0f, 0f, 0f, 0.85f), -12f);
            _namePlateBorder = GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBorder", GlobalCosmicChatTheme.RoundedSprite,
                new Color(GlobalCosmicChatTheme.MentorAccentGold.r, GlobalCosmicChatTheme.MentorAccentGold.g, GlobalCosmicChatTheme.MentorAccentGold.b, 0.90f), -2f);
            GlobalCosmicChatTheme.CreateSlicedLayer(_namePlate, "NamePlateBody", GlobalCosmicChatTheme.DeepBlackCssBodySprite, Color.white, 0f);
            _nameText = PartyUiKit.Label(_namePlate, "Name", "", initTitleFont, 22, GlobalCosmicChatTheme.SpeakerGoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_nameText.transform, 24, 2, 24, 2);
            GlobalCosmicChatTheme.StyleUguiText(_nameText, isSpeaker: true);

            _appliedFontLanguage = null;
            ApplyFontsForLanguage(activeLang);
            RefreshHintLabels();

            Canvas.gameObject.SetActive(false);
        }

        public void SetLanguage(GameLanguage language)
        {
            _languageOverride = language;
            ApplyFontsForLanguage(language);
            RefreshHintLabels();
        }

        private GameLanguage ResolveActiveLanguage()
        {
            return _languageOverride ?? LocalizationCatalog.ActiveLanguage;
        }

        private static bool ContainsCjkCharacters(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0x3000 && c <= 0x303F))
                    return true;
            }
            return false;
        }

        private static bool ContainsArabicCharacters(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ((c >= 0x0600 && c <= 0x06FF) || (c >= 0x0750 && c <= 0x077F) || (c >= 0x08A0 && c <= 0x08FF))
                    return true;
            }
            return false;
        }

        private static Font ResolveFontForLanguage(GameLanguage lang, Font latinFallback)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkFont == null)
                    _cachedCjkFont = TryCreateOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" }, 24);
                return _cachedCjkFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicFont == null)
                    _cachedArabicFont = TryCreateOsFont(new[] { "Segoe UI", "Tahoma", "Noto Sans Arabic", "DejaVu Sans", "Arial" }, 24);
                return _cachedArabicFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return latinFallback ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font ResolveFontForText(GameLanguage lang, string text, Font latinFallback)
        {
            if (lang == GameLanguage.CH || ContainsCjkCharacters(text))
                return ResolveFontForLanguage(GameLanguage.CH, latinFallback);
            if (lang == GameLanguage.AR || ContainsArabicCharacters(text))
                return ResolveFontForLanguage(GameLanguage.AR, latinFallback);
            return ResolveFontForLanguage(lang, latinFallback);
        }

        private static Font TryCreateOsFont(string[] candidates, int size)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(candidates, size);
                if (font != null) return font;
            }
            catch
            {
                // Ambiente headless/CI sem fontes OS registradas cai com segurança em LegacyRuntime.ttf
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void ApplyFontsForLanguage(GameLanguage lang)
        {
            if (_appliedFontLanguage == lang) return;
            _appliedFontLanguage = lang;

            Font titleFont = ResolveFontForLanguage(lang, PartyUiKit.TitleFont);
            Font bodyFont = ResolveFontForLanguage(lang, PartyUiKit.BodyFont);

            if (_nameText != null) _nameText.font = titleFont;
            if (_leftFallback != null) _leftFallback.font = titleFont;
            if (_rightFallback != null) _rightFallback.font = titleFont;
            if (_bodyText != null) _bodyText.font = bodyFont;
            if (_counterText != null) _counterText.font = bodyFont;
            if (_hintAdvanceLabel != null) _hintAdvanceLabel.font = bodyFont;
            if (_hintClickLabel != null) _hintClickLabel.font = bodyFont;
            if (_hintSkipLabel != null) _hintSkipLabel.font = bodyFont;
            if (_quickActionLabel != null) _quickActionLabel.font = bodyFont;
        }

        private static Text HintLabel(Transform parent, string s, GameLanguage lang, Font font)
        {
            var t = PartyUiKit.Label(parent, "H", s, font, 15, PartyUiKit.TextSoft,
                lang == GameLanguage.AR ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            SetHintLabelWidth(t, s, lang);
            return t;
        }

        private static void SetHintLabelWidth(Text label, string s, GameLanguage lang)
        {
            if (label == null) return;
            string safe = s ?? string.Empty;
            float perChar = lang == GameLanguage.CH ? 16f : (lang == GameLanguage.AR ? 11f : 8.2f);
            float w = safe.Trim().Length == 0 ? 10f : Mathf.Max(34f, 10f + safe.Length * perChar);
            ((RectTransform)label.transform).sizeDelta = new Vector2(w, 34f);
        }

        private void RefreshHintLabels()
        {
            var lang = ResolveActiveLanguage();
            ApplyFontsForLanguage(lang);
            TextAnchor hintAlign = lang == GameLanguage.AR ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            if (_hintAdvanceLabel != null)
            {
                string adv = AureaNexoLocalizationCatalog.GetDialogueAdvanceLabel(lang);
                _hintAdvanceLabel.text = adv;
                _hintAdvanceLabel.alignment = hintAlign;
                SetHintLabelWidth(_hintAdvanceLabel, adv, lang);
            }
            if (_hintClickLabel != null && _hintClickKeycap != null)
            {
                string clk = AureaNexoLocalizationCatalog.GetDialogueClickLabel(lang);
                _hintClickLabel.text = clk;
                float perChar = lang == GameLanguage.CH ? 16f : 11f;
                float kw = Mathf.Max(34f, 18f + clk.Length * perChar);
                _hintClickKeycap.sizeDelta = new Vector2(kw, 34f);
                var le = _hintClickKeycap.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.preferredWidth = kw;
                    le.preferredHeight = 34f;
                }
            }
            if (_hintSkipLabel != null)
            {
                string skp = AureaNexoLocalizationCatalog.GetDialogueSkipLabel(lang);
                _hintSkipLabel.text = skp;
                _hintSkipLabel.alignment = hintAlign;
                SetHintLabelWidth(_hintSkipLabel, skp, lang);
            }
            if (_hintsRt != null)
                LayoutRebuilder.MarkLayoutForRebuild(_hintsRt);
        }

        private static Sprite LoadBannerSprite(string resourcePath, ref Sprite cache)
        {
            if (cache != null) return cache;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null || tex.width <= 0 || tex.height <= 0) return null;
            cache = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                BannerSliceBorder);
            return cache;
        }

        private void BuildQuickActionButton(Font initialBodyFont)
        {
            if (_box == null || _quickActionRt != null) return;
            _quickActionRt = PartyUiKit.Place(
                PartyUiKit.Rect(_box, "QuickActionButton"),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(QuickActionOffsetX, ActionRowBottomY),
                new Vector2(QuickActionWidth, QuickActionHeight));

            _quickActionBgImage = _quickActionRt.gameObject.AddComponent<Image>();
            _quickActionBgImage.raycastTarget = true;
            var banner = LoadBannerSprite(BannerActiveResourcePath, ref _cachedBannerActiveSprite)
                ?? LoadBannerSprite(BannerIdleResourcePath, ref _cachedBannerIdleSprite);
            if (banner != null)
            {
                _quickActionBgImage.sprite = banner;
                _quickActionBgImage.type = Image.Type.Sliced;
                _quickActionBgImage.pixelsPerUnitMultiplier = BannerPpuMultiplier;
                _quickActionBgImage.color = Color.white;
            }
            else
            {
                // Graceful obsidian + gold fallback when banner textures are unavailable (e.g. headless/EditMode).
                _quickActionBgImage.sprite = HudUiKit.WhiteSprite;
                _quickActionBgImage.color = new Color(0.05f, 0.06f, 0.09f, 0.96f);
                var outline = _quickActionRt.gameObject.AddComponent<Outline>();
                outline.effectColor = QuickActionKeycapBorder;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            _quickActionButton = _quickActionRt.gameObject.AddComponent<Button>();
            _quickActionButton.targetGraphic = _quickActionBgImage;
            _quickActionButton.transition = Selectable.Transition.ColorTint;
            var colors = _quickActionButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.06f, 0.94f, 1f);
            colors.pressedColor = new Color(0.90f, 0.84f, 0.72f, 1f);
            colors.selectedColor = new Color(1.08f, 1.03f, 0.92f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.70f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            _quickActionButton.colors = colors;
            _quickActionButton.onClick.AddListener(OnQuickActionButtonClicked);

            // 14px left/right clears the 10.5px beveled hex caps on the 768x220 banner sprite (58 / 5.5).
            _quickActionContentRt = PartyUiKit.Stretch(PartyUiKit.Rect(_quickActionRt, "Content"), 14f, 3f, 14f, 3f);
            var hlg = _quickActionContentRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var keycapRt = PartyUiKit.Rect(_quickActionContentRt, "KeycapQ");
            keycapRt.sizeDelta = new Vector2(22f, 22f);
            var keycapBg = keycapRt.gameObject.AddComponent<Image>();
            keycapBg.sprite = HudUiKit.WhiteSprite;
            keycapBg.color = QuickActionKeycapBg;
            keycapBg.raycastTarget = false;
            var keycapOutline = keycapRt.gameObject.AddComponent<Outline>();
            keycapOutline.effectColor = QuickActionKeycapBorder;
            keycapOutline.effectDistance = new Vector2(1f, -1f);
            var keycapLe = keycapRt.gameObject.AddComponent<LayoutElement>();
            keycapLe.minWidth = 22f;
            keycapLe.preferredWidth = 22f;
            keycapLe.minHeight = 22f;
            keycapLe.preferredHeight = 22f;
            keycapLe.flexibleWidth = 0f;
            _quickActionKeycapLabel = PartyUiKit.Label(
                keycapRt, "Key", QuickActionKeyLabel, PartyUiKit.BodyFont, 12,
                QuickActionGoldText, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: false);
            _quickActionKeycapLabel.raycastTarget = false;
            PartyUiKit.Stretch((RectTransform)_quickActionKeycapLabel.transform, 1f, 0f, 1f, 0f);

            var iconRt = PartyUiKit.Rect(_quickActionContentRt, "Icon");
            iconRt.sizeDelta = new Vector2(22f, 22f);
            _quickActionIconImage = iconRt.gameObject.AddComponent<Image>();
            _quickActionIconImage.preserveAspect = true;
            _quickActionIconImage.raycastTarget = false;
            var iconLe = iconRt.gameObject.AddComponent<LayoutElement>();
            iconLe.minWidth = 22f;
            iconLe.preferredWidth = 22f;
            iconLe.minHeight = 22f;
            iconLe.preferredHeight = 22f;
            iconLe.flexibleWidth = 0f;
            iconRt.gameObject.SetActive(false);

            _quickActionLabel = PartyUiKit.Label(
                _quickActionContentRt, "Label", "", initialBodyFont ?? PartyUiKit.BodyFont, 15,
                QuickActionGoldText, TextAnchor.MiddleCenter, FontStyle.Bold, shadow: true);
            _quickActionLabel.resizeTextForBestFit = true;
            _quickActionLabel.resizeTextMinSize = 11;
            _quickActionLabel.resizeTextMaxSize = 16;
            _quickActionLabel.raycastTarget = false;
            var labelRt = (RectTransform)_quickActionLabel.transform;
            labelRt.sizeDelta = new Vector2(0f, 34f);
            var labelLe = _quickActionLabel.gameObject.AddComponent<LayoutElement>();
            labelLe.minWidth = 0f;
            labelLe.flexibleWidth = 0f;

            _quickActionRt.gameObject.SetActive(false);
        }

        /// <summary>
        /// Retrato SEM moldura (regra do Mayke): o busto renderizado da malha do próprio personagem, com fundo
        /// transparente, recortado com borda suave (RectMask2D com softness) — nada de caixa/quadro em volta.
        /// </summary>
        private static RectTransform BuildPortrait(RectTransform box, string name, bool left, out RawImage raw, out Text fallback)
        {
            var rt = PartyUiKit.Place(PartyUiKit.Rect(box, name),
                new Vector2(left ? 0f : 1f, 0.5f), new Vector2(left ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(left ? 118f : -118f, 30f), new Vector2(236f, 252f));
            var mask = rt.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(10, 46);
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(rt, "Inner"));
            raw = inner.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = Color.white;
            fallback = PartyUiKit.Label(inner, "Initial", "", PartyUiKit.TitleFont, 72, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)fallback.transform);
            return rt;
        }

        /// <summary>A fala é do Valerius? (chave de retrato da história "valerius_korr", id do parceiro ou o nome.)</summary>
        public static bool IsValeriusLine(Chapter01DialogueLine line)
        {
            if (line == null || line.Speaker == "Crônicas de ANU") return false;
            string k = line.PortraitKey ?? "";
            return k == PartyCompanionIds.ValeriusLegendaryId || k == ValeriusStoryPortraitKey
                   || (line.Speaker ?? "").StartsWith("Valerius", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Chave de retrato usada pelas falas da história (Chapter01KharDunState).</summary>
        public const string ValeriusStoryPortraitKey = "valerius_korr";

        public RawImage LeftPortraitImage => _leftRaw;
        public RawImage RightPortraitImage => _rightRaw;
        public RectTransform LeftPortrait => _leftPortrait;
        public RectTransform RightPortrait => _rightPortrait;

        public void SetPortraits(Texture valerius, Texture hero, string heroName)
        {
            SetPortraits(valerius, hero, heroName, null);
        }

        public void SetPortraits(Texture valerius, Texture hero, string heroName, string valeriusPortraitKey)
        {
            _valeriusTex = valerius;
            _valeriusTexKey = valerius != null && !string.IsNullOrWhiteSpace(valeriusPortraitKey)
                ? valeriusPortraitKey.Trim()
                : "";
            _heroTex = hero;
            _heroTexKey = hero != null ? "hero" : "";
            if (!string.IsNullOrWhiteSpace(heroName)) _heroName = heroName;
        }

        public void ClearPortraits()
        {
            _valeriusTex = null;
            _valeriusTexKey = "";
            _heroTex = null;
            _heroTexKey = "";
        }

        private float _openedAt;

        /// <summary>Capturas/testes em EditMode: termina o fade de entrada.</summary>
        public void SnapVisible()
        {
            _fade = 1f;
            if (_group != null) _group.alpha = 1f;
        }

        public void Open()
        {
            _openedAt = Time.unscaledTime; // a tecla que fechou o vídeo/abriu o encontro não avança nem pula a 1ª fala
            IsOpen = true;
            Canvas.gameObject.SetActive(true);
            _fade = 0f;
            _group.alpha = 0f;
            PartyUiInputGate.Set("dialogue", true);
        }

        public void Close()
        {
            ClearQuickAction();
            ClearPortraits();
            _languageOverride = null;
            if (!IsOpen) return;
            IsOpen = false;
            VoiceLineService.Instance?.Stop();
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("dialogue", false);
        }

        private static bool IsHeroLine(Chapter01DialogueLine line, string heroName)
        {
            if (line == null) return false;
            string k = (line.PortraitKey ?? "").Trim();
            if (string.Equals(k, "hero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(k, "protagonist", StringComparison.OrdinalIgnoreCase)
                || string.Equals(k, "player", StringComparison.OrdinalIgnoreCase))
                return true;
            if (IsValeriusLine(line)) return false;
            if (!string.IsNullOrEmpty(k)) return false;
            string sp = (line.Speaker ?? "").Trim();
            if (string.IsNullOrEmpty(sp)) return false;
            if (!string.IsNullOrEmpty(heroName) && sp.StartsWith(heroName, StringComparison.OrdinalIgnoreCase)) return true;
            return sp.StartsWith("Kael", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Aelira", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Herói", StringComparison.OrdinalIgnoreCase)
                || sp.StartsWith("Hero", StringComparison.OrdinalIgnoreCase);
        }

        private Transform _choicesRoot;
        private Transform _choicesVerticalRoot;
        private RectTransform _hintsRt;
        private bool _hasActiveChoices;

        /// <summary>
        /// Abre o modal cinematográfico AAA do Koor com botões de escolha (usado em diálogos interativos das Fases 3–6 e NPCs):
        /// retrato sem moldura à esquerda, placa flutuante de nome, máquina de escrever anti-pulo (52 chars/s), voz e botões
        /// estilizados logo abaixo do texto. Quando há 3 ou mais escolhas, empilha verticalmente para evitar truncamento.
        /// </summary>
        public void ShowInteractiveDialogue(
            string speaker,
            string portraitKey,
            string body,
            System.Collections.Generic.IList<(string Label, Action OnClick)> choices,
            Action onClose,
            string closeLabel = null)
        {
            if (!IsOpen) Open();
            ClearQuickAction();
            ClearPortraits();
            EnsureChoicesRoot();
            ClearChoices();

            int choiceCount = choices != null ? choices.Count : 0;
            bool hasChoices = choiceCount > 0;
            bool useVerticalStack = choiceCount >= 3;
            int totalButtons = choiceCount + 1;
            const float vBtnHeight = 36f;
            const float vBtnSpacing = 6f;
            float vStackHeight = useVerticalStack ? (totalButtons * vBtnHeight + (totalButtons - 1) * vBtnSpacing) : 48f;
            float choicesAreaHeight = useVerticalStack ? (vStackHeight + 24f) : 78f;

            _hasActiveChoices = true;
            _onInteractiveClosed = onClose;
            if (_box != null)
            {
                float boxH = useVerticalStack
                    ? Mathf.Max(360f, 224f + vStackHeight)
                    : (hasChoices ? 328f : 268f);
                _box.sizeDelta = new Vector2(1180f, boxH);
            }

            if (useVerticalStack && _choicesVerticalRoot != null)
            {
                var vrt = (RectTransform)_choicesVerticalRoot;
                vrt.offsetMin = new Vector2(250f, 14f);
                vrt.offsetMax = new Vector2(-46f, 14f + vStackHeight);
            }

            var line = new Chapter01DialogueLine
            {
                Speaker = speaker ?? "",
                PortraitKey = portraitKey ?? "",
                Text = body ?? ""
            };
            ShowLineInternal(line, 0, 0, hasChoicesArea: true, choicesAreaBottomPad: choicesAreaHeight);

            Transform activeParent = useVerticalStack ? _choicesVerticalRoot : _choicesRoot;
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    var captured = choices[i].OnClick;
                    AddChoiceButton(activeParent, choices[i].Label, () => captured?.Invoke(), isClose: false, isStacked: useVerticalStack);
                }
            }
            AddChoiceButton(
                activeParent,
                string.IsNullOrEmpty(closeLabel) ? PlanetDiscover.Core.LocalizationCatalog.T("Fechar [Esc]", "Close [Esc]") : closeLabel,
                () => { Close(); onClose?.Invoke(); },
                isClose: true,
                isStacked: useVerticalStack);

            if (_choicesRoot != null) _choicesRoot.gameObject.SetActive(!useVerticalStack);
            if (_choicesVerticalRoot != null) _choicesVerticalRoot.gameObject.SetActive(useVerticalStack);
            if (_hintsRt != null) _hintsRt.gameObject.SetActive(false);
        }

        private void EnsureChoicesRoot()
        {
            if (_box == null) return;
            if (_choicesRoot == null)
            {
                var go = new GameObject("InteractiveChoices", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(_box, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(250f, 18f);
                rt.offsetMax = new Vector2(-46f, 66f);
                var hlg = go.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleRight;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = true;
                _choicesRoot = go.transform;
                go.SetActive(false);
            }
            if (_choicesVerticalRoot == null)
            {
                var go = new GameObject("InteractiveChoicesVertical", typeof(RectTransform), typeof(VerticalLayoutGroup));
                go.transform.SetParent(_box, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.offsetMin = new Vector2(250f, 14f);
                rt.offsetMax = new Vector2(-46f, 176f);
                var vlg = go.GetComponent<VerticalLayoutGroup>();
                vlg.spacing = 6f;
                vlg.childAlignment = TextAnchor.LowerCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
                _choicesVerticalRoot = go.transform;
                go.SetActive(false);
            }
        }

        private void ClearChoices()
        {
            if (_choicesRoot != null)
            {
                for (int i = _choicesRoot.childCount - 1; i >= 0; i--)
                    Destroy(_choicesRoot.GetChild(i).gameObject);
            }
            if (_choicesVerticalRoot != null)
            {
                for (int i = _choicesVerticalRoot.childCount - 1; i >= 0; i--)
                    Destroy(_choicesVerticalRoot.GetChild(i).gameObject);
            }
        }

        private void AddChoiceButton(Transform parent, string label, Action onClick, bool isClose, bool isStacked)
        {
            if (parent == null) return;
            var go = new GameObject("ChoiceBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            if (isStacked)
            {
                le.minWidth = 240f;
                le.minHeight = 36f;
                le.preferredHeight = 36f;
                le.flexibleWidth = 1f;
            }
            else
            {
                le.minWidth = isClose ? 154f : 200f;
                le.preferredHeight = 44f;
                le.flexibleWidth = isClose ? 0f : 1f;
            }
            var img = go.GetComponent<Image>();
            img.color = isClose ? new Color(0.16f, 0.06f, 0.09f, 0.94f) : new Color(0.06f, 0.14f, 0.26f, 0.96f);
            var outl = go.AddComponent<Outline>();
            outl.effectColor = isClose ? new Color(0.88f, 0.36f, 0.44f, 0.85f) : new Color(0.94f, 0.78f, 0.36f, 0.88f);
            outl.effectDistance = new Vector2(1.5f, -1.5f);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var lbl = PartyUiKit.Label(
                go.transform, "Lbl", label ?? "",
                ResolveFontForText(ResolveActiveLanguage(), label, PartyUiKit.BodyFont),
                isStacked ? 15 : 16,
                isClose ? new Color(1.00f, 0.86f, 0.88f, 1f) : new Color(1.00f, 0.96f, 0.84f, 1f),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 11;
            lbl.resizeTextMaxSize = isStacked ? 15 : 16;
            PartyUiKit.Stretch((RectTransform)lbl.transform, 14, 2, 14, 2);
        }

        /// <summary>Mostra uma fala (index/total para o contador).</summary>
        public void ShowLine(Chapter01DialogueLine line, int index, int total)
        {
            _hasActiveChoices = false;
            ClearQuickAction();
            if (_choicesRoot != null) _choicesRoot.gameObject.SetActive(false);
            if (_choicesVerticalRoot != null) _choicesVerticalRoot.gameObject.SetActive(false);
            if (_hintsRt != null) _hintsRt.gameObject.SetActive(true);
            if (_box != null) _box.sizeDelta = new Vector2(1180f, 236f);
            ShowLineInternal(line, index, total, hasChoicesArea: false);
        }

        /// <summary>
        /// Exibe um botão rápido obsidiana+ouro ao lado das dicas de tecla (ex.: "Ir ao Empório")
        /// sem disparar AdvanceRequested no ClickCatcher.
        /// </summary>
        public void SetQuickAction(string label, Sprite icon, Action onTriggered)
        {
            if (string.IsNullOrWhiteSpace(label) || onTriggered == null)
            {
                ClearQuickAction();
                return;
            }
            if (_quickActionRt == null) return;

            _onQuickAction = onTriggered;
            if (_quickActionLabel != null)
            {
                string trimmed = label.Trim();
                _quickActionLabel.font = ResolveFontForText(ResolveActiveLanguage(), trimmed, PartyUiKit.BodyFont);
                _quickActionLabel.text = trimmed;
                _quickActionLabel.alignment = TextAnchor.MiddleCenter;
            }
            if (_quickActionIconImage != null)
            {
                _quickActionIconImage.sprite = icon;
                _quickActionIconImage.gameObject.SetActive(icon != null);
            }
            _quickActionRt.gameObject.SetActive(true);
            UpdateBottomActionLayout();
            if (_quickActionContentRt != null && _quickActionRt.gameObject.activeInHierarchy)
                LayoutRebuilder.ForceRebuildLayoutImmediate(_quickActionContentRt);
        }

        public void ClearQuickAction()
        {
            _onQuickAction = null;
            if (_quickActionRt != null)
                _quickActionRt.gameObject.SetActive(false);
            if (_quickActionIconImage != null)
            {
                _quickActionIconImage.sprite = null;
                _quickActionIconImage.gameObject.SetActive(false);
            }
            if (_quickActionLabel != null)
                _quickActionLabel.text = string.Empty;
            UpdateBottomActionLayout();
        }

        public void TriggerQuickAction()
        {
            if (!HasQuickAction) return;
            UIInputBlocker.SwallowPointer();
            var cb = _onQuickAction;
            ClearQuickAction();
            cb?.Invoke();
        }

        private void OnQuickActionButtonClicked()
        {
            if (Time.unscaledTime - _openedAt < 0.25f) return;
            TriggerQuickAction();
        }

        private void UpdateBottomActionLayout()
        {
            bool showQuick = HasQuickAction;
            if (_hintsRt != null)
            {
                _hintsRt.anchoredPosition = new Vector2(showQuick ? HintsCompactOffsetX : 0f, ActionRowBottomY);
                _hintsRt.sizeDelta = new Vector2(showQuick ? HintsCompactWidth : HintsCenteredWidth, 40f);
            }
            if (_quickActionRt != null)
            {
                _quickActionRt.anchoredPosition = new Vector2(QuickActionOffsetX, ActionRowBottomY);
                _quickActionRt.sizeDelta = new Vector2(QuickActionWidth, QuickActionHeight);
            }
            if (!_hasActiveChoices && _bodyText != null)
            {
                var bodyRt = (RectTransform)_bodyText.transform;
                float bottomPad = showQuick ? BodyBottomPadWithQuickAction : BodyBottomPadDefault;
                bodyRt.offsetMin = new Vector2(bodyRt.offsetMin.x, bottomPad);
            }
        }

        private void ShowLineInternal(Chapter01DialogueLine line, int index, int total, bool hasChoicesArea, float choicesAreaBottomPad = 78f)
        {
            if (line == null) return;
            if (!IsOpen) Open();
            RefreshHintLabels();
            CurrentSpeaker = line.Speaker ?? "";
            _fullText = line.Text ?? "";
            _visibleChars = 0f;
            _counterText.text = total > 0 ? $"{index + 1}/{total}" : "";

            string portraitKey = (line.PortraitKey ?? "").Trim();
            bool narrator = string.Equals(line.Speaker, "Crônicas de ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(line.Speaker, "Chronicles of ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(portraitKey, "narrator", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(line.Speaker);
            bool isValerius = IsValeriusLine(line);
            bool isHero = !narrator && IsHeroLine(line, _heroName);
            bool isNpcLeft = !narrator && !isHero;
            bool isHeroKey = string.Equals(portraitKey, "hero", StringComparison.OrdinalIgnoreCase);

            bool canReuseCachedLeft = _valeriusTex != null
                && !string.IsNullOrEmpty(portraitKey)
                && !isHeroKey
                && (string.Equals(_valeriusTexKey, portraitKey, StringComparison.OrdinalIgnoreCase)
                    || (string.IsNullOrEmpty(_valeriusTexKey)
                        && string.Equals(portraitKey, ValeriusStoryPortraitKey, StringComparison.OrdinalIgnoreCase)));

            Texture leftTex = null;
            if (isNpcLeft)
            {
                if (canReuseCachedLeft)
                    leftTex = _valeriusTex;
                else if (!string.IsNullOrEmpty(portraitKey) && !isHeroKey)
                    leftTex = CharacterPortraitView.LoadForDialogueSpeaker(portraitKey, line.Speaker, fallbackToHero: false);
                else if (!string.IsNullOrWhiteSpace(line.Speaker))
                    leftTex = CharacterPortraitView.LoadForDialogueSpeaker(null, line.Speaker, fallbackToHero: false);
            }
            Texture rightTex = isHero
                ? (CharacterPortraitView.LoadForDialogueSpeaker(line.PortraitKey, line.Speaker, fallbackToHero: false)
                    ?? (_heroTexKey == "hero" ? _heroTex : null)
                    ?? CharacterPortraitView.LoadPreferred("hero"))
                : null;

            _leftPortrait.gameObject.SetActive(isNpcLeft);
            _rightPortrait.gameObject.SetActive(isHero);
            string npcInit = !string.IsNullOrWhiteSpace(CurrentSpeaker) ? CurrentSpeaker.Trim().Substring(0, 1).ToUpperInvariant() : "?";
            ApplyPortrait(_leftRaw, _leftFallback, leftTex, npcInit);
            ApplyPortrait(_rightRaw, _rightFallback, rightTex, string.IsNullOrEmpty(_heroName) ? "K" : _heroName.Substring(0, 1));

            GameLanguage activeLang = ResolveActiveLanguage();
            _namePlate.gameObject.SetActive(true);
            string displaySpeaker = narrator ? PlanetDiscover.Core.LocalizationCatalog.T("Crônicas de ANU", "Chronicles of ANU", activeLang) : CurrentSpeaker;
            _nameText.font = ResolveFontForText(activeLang, displaySpeaker, PartyUiKit.TitleFont);
            _nameText.text = displaySpeaker;
            Color accent = narrator
                ? GlobalCosmicChatTheme.NarratorAccentIndigo
                : (isNpcLeft ? GlobalCosmicChatTheme.MentorAccentGold : GlobalCosmicChatTheme.HeroAccentCyan);
            _boxChrome?.SetAccent(accent);
            if (_namePlateBorder != null)
                _namePlateBorder.color = new Color(accent.r, accent.g, accent.b, 0.90f);
            _nameText.color = narrator
                ? GlobalCosmicChatTheme.SpeakerGoldText
                : (isNpcLeft ? GlobalCosmicChatTheme.SpeakerGoldText : GlobalCosmicChatTheme.SpeakerCyanText);
            var npRt = _namePlate;
            if (isHero)
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(1f, 1f);
                npRt.pivot = new Vector2(1f, 0.5f);
                npRt.anchoredPosition = new Vector2(-240f, 0f);
            }
            else if (isNpcLeft)
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(0f, 1f);
                npRt.pivot = new Vector2(0f, 0.5f);
                npRt.anchoredPosition = new Vector2(240f, 0f);
            }
            else
            {
                npRt.anchorMin = npRt.anchorMax = new Vector2(0.5f, 1f);
                npRt.pivot = new Vector2(0.5f, 0.5f);
                npRt.anchoredPosition = Vector2.zero;
            }

            var bodyRt = (RectTransform)_bodyText.transform;
            float l = isNpcLeft ? 250f : 70f, r = isHero ? 250f : 70f;
            if (narrator) { l = 120f; r = 120f; }
            float bottomPad = hasChoicesArea ? choicesAreaBottomPad : (HasQuickAction ? BodyBottomPadWithQuickAction : BodyBottomPadDefault);
            bodyRt.offsetMin = new Vector2(l, bottomPad);
            bodyRt.offsetMax = new Vector2(-r, -46f);
            _bodyText.font = ResolveFontForText(activeLang, _fullText, PartyUiKit.BodyFont);
            _bodyText.fontStyle = narrator ? FontStyle.Italic : FontStyle.Normal;
            bool isArabicBody = activeLang == GameLanguage.AR || ContainsArabicCharacters(_fullText);
            _bodyText.alignment = narrator
                ? TextAnchor.UpperCenter
                : (isArabicBody ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            _bodyText.color = GlobalCosmicChatTheme.BodyWhiteText;
            _bodyText.text = "";

            if (Application.isPlaying)
            {
                bool heroIsFemale = GameSettingsManager.HeroGender == HeroProtagonistGender.Female;
                string voiceKey = !string.IsNullOrEmpty(portraitKey) && !isHero
                    ? portraitKey
                    : (isValerius ? ValeriusStoryPortraitKey : line.Speaker);
                string charId = VoiceLineService.ResolveCharacterId(line.Speaker, voiceKey, heroIsFemale);
                VoiceLineService.EnsureGlobal()?.PlayLine(charId, line.Text, line.VideoCueId);
            }
        }

        private static void ApplyPortrait(RawImage raw, Text fallback, Texture tex, string initial)
        {
            CharacterPortraitView.ApplyUnstretched(raw, tex);
            raw.color = tex != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            fallback.text = tex != null ? "" : initial;
        }

        /// <summary>Completa a fala que está sendo digitada (1º clique) — devolve true se havia texto pendente.</summary>
        public bool CompleteTyping()
        {
            if (!IsTyping) return false;
            _visibleChars = _fullText.Length;
            _bodyText.text = _fullText;
            return true;
        }

        public void TickTypewriter(float dt)
        {
            if (!IsOpen) return;
            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + dt / 0.18f);
                _group.alpha = _fade;
            }
            _boxChrome?.TickPulse(Time.unscaledTime, _fade);
            if (_visibleChars < _fullText.Length)
            {
                _visibleChars = Mathf.Min(_fullText.Length, _visibleChars + dt * CharsPerSecond);
                int n = Mathf.FloorToInt(_visibleChars);
                // a parte que ainda não apareceu ocupa espaço invisível: as linhas não pulam durante a digitação
                _bodyText.text = n >= _fullText.Length ? _fullText
                    : _fullText.Substring(0, n) + "<color=#00000000>" + _fullText.Substring(n) + "</color>";
            }
        }

        private Action _onInteractiveClosed;

        private static bool WasQuickActionShortcutPressed()
        {
            if (GameInputBindings.IsListening || GameInputBindings.IsTextInputFocused()) return false;
            var kb = Keyboard.current;
            return kb != null && kb.qKey.wasPressedThisFrame;
        }

        private void Update()
        {
            if (!IsOpen) return;
            TickTypewriter(Time.unscaledDeltaTime);
            if (Time.unscaledTime - _openedAt < 0.25f) return;
            if (DesktopInputRouter.WasCloseModalPressed())
            {
                if (_hasActiveChoices)
                {
                    var cb = _onInteractiveClosed;
                    _onInteractiveClosed = null;
                    Close();
                    cb?.Invoke();
                    return;
                }
                SkipRequested?.Invoke();
                return;
            }
            if (HasQuickAction && !_hasActiveChoices && WasQuickActionShortcutPressed())
            {
                TriggerQuickAction();
                return;
            }
            if (DesktopInputRouter.WasInteractOrConfirmPressed())
            {
                if (_hasActiveChoices) { CompleteTyping(); return; }
                AdvanceRequested?.Invoke();
            }
        }

        private void OnDisable()
        {
            ClearQuickAction();
            ClearPortraits();
            _languageOverride = null;
            if (IsOpen)
            {
                VoiceLineService.Instance?.Stop();
                PartyUiInputGate.Set("dialogue", false);
            }
        }
    }
}
