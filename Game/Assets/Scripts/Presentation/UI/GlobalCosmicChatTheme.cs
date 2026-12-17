using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UguiImage = UnityEngine.UI.Image;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tema visual GLOBAL AAA para TODOS os chats, diálogos, sussurros, legendas e comunicações
    /// do Planet Discover (UGUI e UI Toolkit):
    /// - Reutiliza uma única fonte de verdade das molduras personalizadas em alta resolução
    ///   (<c>dialogue_balloon_cosmic_frame</c> 9-slice e <c>dialogue_portrait_cosmic_frame</c>);
    /// - Corpo preto profundo obsidiana calibrado para Linear Color Space (zero tom marrom),
    ///   letras brancas puras com sombra/contorno de alto contraste e efeito CSS profundo nas bordas
    ///   (sombra difusa externa + aura neon respirante + vinheta interna + Painter2D no UI Toolkit).
    /// </summary>
    public static class GlobalCosmicChatTheme
    {
        public const string StyleSheetResourcePath = "UI/GlobalCosmicChat";
        public const string BalloonFrameResourcePath = "Textures/UI/Dialogue/dialogue_balloon_cosmic_frame";
        public const string PortraitFrameResourcePath = "Textures/UI/Dialogue/dialogue_portrait_cosmic_frame";
        public const string CosmicBackdropResourcePath = "Textures/UI/Dialogue/dialogue_cosmic_backdrop_aaa";
        public const string TopCrestResourcePath = "Textures/UI/Dialogue/dialogue_top_crest_aaa";

        // Paleta oficial calibrada para Linear Color Space
        public static readonly Color PureDeepBlackFill = new Color(0.004f, 0.005f, 0.010f, 0.98f);
        public static readonly Color HeroAccentCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        public static readonly Color MentorAccentGold = new Color(1.00f, 0.78f, 0.34f, 1f);
        public static readonly Color NarratorAccentIndigo = new Color(0.60f, 0.56f, 1.00f, 1f);
        public static readonly Color BossAccentCrimson = new Color(1.00f, 0.34f, 0.48f, 1f);

        public static readonly Color SpeakerGoldText = new Color(1.00f, 0.85f, 0.42f, 1f);
        public static readonly Color SpeakerCyanText = new Color(0.42f, 0.94f, 1.00f, 1f);
        public static readonly Color BodyWhiteText = new Color(0.99f, 0.995f, 1.00f, 1f);
        public static readonly Color DirectionIceText = new Color(0.78f, 0.90f, 0.99f, 0.94f);
        public static readonly Color HintIceText = new Color(0.86f, 0.94f, 1.00f, 0.94f);

        private static StyleSheet _sheet;
        private static bool _sheetLoaded;
        private static Texture2D _balloonFrameTex;
        private static Texture2D _portraitFrameTex;
        private static Texture2D _cosmicBackdropTex;
        private static Texture2D _topCrestTex;
        private static Sprite _balloonFrameSprite;
        private static Sprite _portraitFrameSprite;
        private static Sprite _cosmicBackdropSprite;
        private static Sprite _topCrestSprite;
        private static bool _customArtLoaded;

        private static Sprite _deepBlackCssBodySprite;
        private static Sprite _deepShadowSprite;
        private static Sprite _dividerGradientSprite;
        private static Sprite _roundedSprite;
        private static Sprite _hollowBorderSprite;
        private static Sprite _tailTriangleSprite;

        public static StyleSheet LoadStyleSheet()
        {
            if (!_sheetLoaded)
            {
                _sheetLoaded = true;
                _sheet = Resources.Load<StyleSheet>(StyleSheetResourcePath);
            }
            return _sheet;
        }

        public static Texture2D BalloonFrameTexture { get { EnsureCustomArtLoaded(); return _balloonFrameTex; } }
        public static Texture2D PortraitFrameTexture { get { EnsureCustomArtLoaded(); return _portraitFrameTex; } }
        public static Sprite BalloonFrameSprite { get { EnsureCustomArtLoaded(); return _balloonFrameSprite; } }
        public static Sprite PortraitFrameSprite { get { EnsureCustomArtLoaded(); return _portraitFrameSprite; } }
        public static Sprite CosmicBackdropSprite { get { EnsureCustomArtLoaded(); return _cosmicBackdropSprite; } }
        public static Sprite TopCrestSprite { get { EnsureCustomArtLoaded(); return _topCrestSprite; } }

        private static void EnsureCustomArtLoaded()
        {
            if (_customArtLoaded) return;
            _customArtLoaded = true;

            _balloonFrameTex = Resources.Load<Texture2D>(BalloonFrameResourcePath);
            if (_balloonFrameTex != null && _balloonFrameTex.width > 64 && _balloonFrameTex.height > 64)
            {
                float bx = Mathf.Clamp(_balloonFrameTex.width * 0.175f, 24f, _balloonFrameTex.width * 0.36f);
                float by = Mathf.Clamp(_balloonFrameTex.height * 0.250f, 24f, _balloonFrameTex.height * 0.38f);
                _balloonFrameSprite = Sprite.Create(
                    _balloonFrameTex,
                    new Rect(0, 0, _balloonFrameTex.width, _balloonFrameTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(bx, by, bx, by));
                _balloonFrameSprite.name = "PD_GlobalCosmicChatFrame";
            }

            _portraitFrameTex = Resources.Load<Texture2D>(PortraitFrameResourcePath);
            if (_portraitFrameTex != null && _portraitFrameTex.width > 32 && _portraitFrameTex.height > 32)
            {
                _portraitFrameSprite = Sprite.Create(
                    _portraitFrameTex,
                    new Rect(0, 0, _portraitFrameTex.width, _portraitFrameTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _portraitFrameSprite.name = "PD_GlobalCosmicPortraitFrame";
            }

            _cosmicBackdropTex = Resources.Load<Texture2D>(CosmicBackdropResourcePath);
            if (_cosmicBackdropTex != null && _cosmicBackdropTex.width > 64 && _cosmicBackdropTex.height > 64)
            {
                _cosmicBackdropSprite = Sprite.Create(
                    _cosmicBackdropTex,
                    new Rect(0, 0, _cosmicBackdropTex.width, _cosmicBackdropTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _cosmicBackdropSprite.name = "PD_GlobalCosmicBackdropAAA";
            }

            _topCrestTex = Resources.Load<Texture2D>(TopCrestResourcePath);
            if (_topCrestTex != null && _topCrestTex.width > 32 && _topCrestTex.height > 16)
            {
                _topCrestSprite = Sprite.Create(
                    _topCrestTex,
                    new Rect(0, 0, _topCrestTex.width, _topCrestTex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                _topCrestSprite.name = "PD_GlobalCosmicTopCrestAAA";
            }
        }

        /// <summary>
        /// Controlador leve retornado por <see cref="ApplyToUguiBox"/> para atualizar cor de destaque,
        /// visibilidade, alpha (fade-in/fade-out) e pulso CSS respiratório em 60 FPS sem alocações.
        /// </summary>
        public sealed class UguiChatChrome
        {
            public UguiImage OuterDepthShadow;
            public UguiImage OuterNeonHalo;
            public UguiImage InnerBorder;
            public UguiImage BodyBg;
            public UguiImage CustomFrameOverlay;
            public UguiImage TopCrestOverlay;
            public Color AccentColor = HeroAccentCyan;

            public void SetAccent(Color accent)
            {
                AccentColor = accent;
                if (InnerBorder != null)
                    InnerBorder.color = new Color(accent.r, accent.g, accent.b, 0.78f);
                if (OuterNeonHalo != null)
                    OuterNeonHalo.color = new Color(accent.r, accent.g, accent.b, 0.24f);
            }

            public void SetVisible(bool visible)
            {
                if (OuterDepthShadow != null) OuterDepthShadow.enabled = visible;
                if (OuterNeonHalo != null) OuterNeonHalo.enabled = visible;
                if (InnerBorder != null) InnerBorder.enabled = visible;
                if (BodyBg != null) BodyBg.enabled = visible;
                if (CustomFrameOverlay != null) CustomFrameOverlay.enabled = visible;
                if (TopCrestOverlay != null) TopCrestOverlay.enabled = visible;
            }

            public void SetAlpha(float alpha)
            {
                float a = Mathf.Clamp01(alpha);
                if (OuterDepthShadow != null) OuterDepthShadow.color = new Color(0f, 0f, 0f, 0.90f * a);
                if (OuterNeonHalo != null) OuterNeonHalo.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.26f * a);
                if (InnerBorder != null) InnerBorder.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.78f * a);
                if (BodyBg != null) BodyBg.color = new Color(1f, 1f, 1f, a);
                if (CustomFrameOverlay != null) CustomFrameOverlay.color = new Color(1f, 1f, 1f, a);
                if (TopCrestOverlay != null) TopCrestOverlay.color = new Color(1f, 1f, 1f, a);
            }

            public void TickPulse(float elapsed, float alphaMultiplier = 1f)
            {
                if (OuterNeonHalo == null || !OuterNeonHalo.enabled) return;
                float breath = (0.20f + 0.08f * Mathf.Sin(elapsed * 2.4f)) * Mathf.Clamp01(alphaMultiplier);
                OuterNeonHalo.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, breath);
            }
        }

        /// <summary>
        /// Controlador leve retornado por <see cref="ApplyToUguiPortrait"/> para sincronizar medalhão de perfil 2D.
        /// </summary>
        public sealed class UguiPortraitChrome
        {
            public RectTransform Container;
            public UguiImage Halo;
            public UguiImage Backdrop;
            public UguiImage CustomRim;
            public RawImage Photo;
            public Color AccentColor = HeroAccentCyan;

            public void SetVisible(bool visible)
            {
                if (Container != null) Container.gameObject.SetActive(visible);
                if (Photo != null) Photo.enabled = visible;
            }

            public void SetAccent(Color accent)
            {
                AccentColor = accent;
                if (Halo != null)
                    Halo.color = new Color(accent.r, accent.g, accent.b, 0.34f);
            }

            public void SetAlpha(float alpha)
            {
                float a = Mathf.Clamp01(alpha);
                if (Halo != null) Halo.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.34f * a);
                if (Backdrop != null) Backdrop.color = new Color(1f, 1f, 1f, a);
                if (CustomRim != null) CustomRim.color = new Color(1f, 1f, 1f, a);
                if (Photo != null) Photo.color = new Color(1f, 1f, 1f, a);
            }
        }

        /// <summary>
        /// Controlador leve retornado por <see cref="ApplyToUitkBox"/> para repintura de pulso VFX e troca de destaque.
        /// </summary>
        public sealed class UitkChatChrome
        {
            public VisualElement Box;
            public VisualElement VfxLayer;
            public VisualElement FrameArtOverlay;
            public Color AccentPrimary = MentorAccentGold;
            public Color AccentSecondary = HeroAccentCyan;
            public float Intensity = 1f;

            public void SetAccent(Color primary, Color secondary)
            {
                AccentPrimary = primary;
                AccentSecondary = secondary;
                VfxLayer?.MarkDirtyRepaint();
            }

            public void Repaint()
            {
                VfxLayer?.MarkDirtyRepaint();
            }
        }

        /// <summary>
        /// Aplica o padrão global AAA Cósmico-Obsidiana em QUALQUER caixa UGUI de chat, diálogo ou legenda:
        /// sombra CSS externa profunda + halo neon respirante + borda luminosa fina + corpo preto obsidiana vítreo
        /// + moldura personalizada 9-slice <c>dialogue_balloon_cosmic_frame</c>.
        /// </summary>
        public static UguiChatChrome ApplyToUguiBox(
            RectTransform boxRt,
            UguiImage existingBgImage = null,
            Color? accent = null,
            float frameInset = -10f,
            float framePpuMultiplier = 3.2f,
            bool compact = false,
            bool insertBehindChildren = true)
        {
            var chrome = new UguiChatChrome { AccentColor = accent ?? HeroAccentCyan };
            if (boxRt == null) return chrome;

            EnsureCustomArtLoaded();
            Color ac = chrome.AccentColor;
            float shadowExpand = compact ? 18f : 26f;
            float haloExpand = compact ? 13f : 20f;
            float borderExpand = compact ? 2.0f : 2.5f;

            // 1. Sombra CSS profunda externa (box-shadow)
            var shadow = CreateSlicedLayer(boxRt, "GlobalChat_OuterDepthShadow", DeepShadowSprite,
                new Color(0f, 0f, 0f, 0.90f), -shadowExpand);
            var shRt = (RectTransform)shadow.transform;
            shRt.offsetMin = new Vector2(-shadowExpand, -(shadowExpand + (compact ? 4f : 7f)));
            shRt.offsetMax = new Vector2(shadowExpand, shadowExpand - (compact ? 4f : 6f));
            chrome.OuterDepthShadow = shadow;

            // 2. Aura neon respirante CSS nas bordas
            var halo = CreateSlicedLayer(boxRt, "GlobalChat_OuterNeonHalo", DeepShadowSprite,
                new Color(ac.r, ac.g, ac.b, 0.26f), -haloExpand);
            chrome.OuterNeonHalo = halo;

            // 3. Borda fina luminosa VAZADA (HollowBorderSprite: centro 100% transparente — impossível chapar o fundo!)
            var border = CreateSlicedLayer(boxRt, "GlobalChat_InnerBorder", HollowBorderSprite,
                new Color(ac.r, ac.g, ac.b, 0.78f), -borderExpand);
            chrome.InnerBorder = border;

            // 4. Corpo PRETO PROFUNDO obsidiana AAA (vidro cósmico com nebulosa + astrolábio)
            // Deixamos existingBgImage transparente e sempre criamos o filho GlobalChat_BodyBg ACIMA do InnerBorder.
            if (existingBgImage != null)
            {
                existingBgImage.sprite = null;
                existingBgImage.color = new Color(0f, 0f, 0f, 0f);
                existingBgImage.raycastTarget = false;
            }
            if (_cosmicBackdropSprite != null)
            {
                var bgGo = new GameObject("GlobalChat_BodyBg", typeof(RectTransform), typeof(UguiImage));
                bgGo.transform.SetParent(boxRt, false);
                var bgRt = (RectTransform)bgGo.transform;
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = new Vector2(2f, 2f);
                bgRt.offsetMax = new Vector2(-2f, -2f);
                var bgImg = bgGo.GetComponent<UguiImage>();
                bgImg.sprite = _cosmicBackdropSprite;
                bgImg.type = UguiImage.Type.Simple;
                bgImg.preserveAspect = false;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
                chrome.BodyBg = bgImg;
            }
            else
            {
                chrome.BodyBg = CreateSlicedLayer(boxRt, "GlobalChat_BodyBg", DeepBlackCssBodySprite, Color.white, 0f);
            }

            // 5. Arte personalizada AAA 9-slice (dialogue_balloon_cosmic_frame)
            if (_balloonFrameSprite != null)
            {
                var frame = CreateSlicedLayer(boxRt, "GlobalChat_CosmicFrameArt", _balloonFrameSprite, Color.white, frameInset);
                frame.pixelsPerUnitMultiplier = compact ? Mathf.Max(framePpuMultiplier, 4.2f) : Mathf.Min(framePpuMultiplier, 2.2f);
                chrome.CustomFrameOverlay = frame;
            }

            // 6. Crista estelar esculpida centralizada no topo da moldura (somente em caixas de diálogo principais)
            if (!compact && _topCrestSprite != null)
            {
                var crestGo = new GameObject("GlobalChat_TopCrestAAA", typeof(RectTransform), typeof(UguiImage));
                crestGo.transform.SetParent(boxRt, false);
                var cRt = (RectTransform)crestGo.transform;
                cRt.anchorMin = new Vector2(0.5f, 1f);
                cRt.anchorMax = new Vector2(0.5f, 1f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(0f, -frameInset * 0.55f);
                cRt.sizeDelta = new Vector2(280f, 64f);
                var cImg = crestGo.GetComponent<UguiImage>();
                cImg.sprite = _topCrestSprite;
                cImg.preserveAspect = true;
                cImg.color = Color.white;
                cImg.raycastTarget = false;
                chrome.TopCrestOverlay = cImg;
            }

            if (insertBehindChildren)
            {
                int idx = 0;
                shadow.transform.SetSiblingIndex(idx++);
                halo.transform.SetSiblingIndex(idx++);
                border.transform.SetSiblingIndex(idx++);
                if (chrome.BodyBg != null)
                    chrome.BodyBg.transform.SetSiblingIndex(idx++);
                if (chrome.CustomFrameOverlay != null)
                    chrome.CustomFrameOverlay.transform.SetSiblingIndex(idx++);
                if (chrome.TopCrestOverlay != null)
                    chrome.TopCrestOverlay.transform.SetSiblingIndex(idx);
            }

            return chrome;
        }

        /// <summary>
        /// Emoldura um retrato 2D UGUI com o medalhão cósmico global (<c>dialogue_portrait_cosmic_frame</c>),
        /// fundo obsidiana, halo neon e recorte suave sem esticar a foto.
        /// </summary>
        public static UguiPortraitChrome ApplyToUguiPortrait(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size,
            Color? accent = null,
            float photoInset = 10f)
        {
            EnsureCustomArtLoaded();
            Color ac = accent ?? HeroAccentCyan;

            var rootGo = new GameObject(name, typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = anchorMin;
            rootRt.anchorMax = anchorMax;
            rootRt.pivot = pivot;
            rootRt.anchoredPosition = anchoredPosition;
            rootRt.sizeDelta = size;

            var halo = CreateSlicedLayer(rootRt, "PortraitHalo", DeepShadowSprite, new Color(ac.r, ac.g, ac.b, 0.34f), -10f);
            var back = CreateSlicedLayer(rootRt, "PortraitBack", DeepBlackCssBodySprite, Color.white, Mathf.Max(3f, photoInset * 0.55f));

            var maskGo = new GameObject("PortraitMask", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(rootRt, false);
            var maskRt = (RectTransform)maskGo.transform;
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = new Vector2(photoInset, photoInset);
            maskRt.offsetMax = new Vector2(-photoInset, -photoInset);
            maskGo.GetComponent<RectMask2D>().softness = new Vector2Int(4, 4);

            var photoGo = new GameObject("PortraitPhoto", typeof(RectTransform));
            photoGo.transform.SetParent(maskRt, false);
            var photoRt = (RectTransform)photoGo.transform;
            photoRt.anchorMin = Vector2.zero;
            photoRt.anchorMax = Vector2.one;
            photoRt.offsetMin = Vector2.zero;
            photoRt.offsetMax = Vector2.zero;
            var raw = photoGo.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;

            UguiImage rimImg = null;
            if (_portraitFrameSprite != null)
            {
                var rimGo = new GameObject("PortraitCosmicRim", typeof(RectTransform), typeof(UguiImage));
                rimGo.transform.SetParent(rootRt, false);
                var rimRt = (RectTransform)rimGo.transform;
                rimRt.anchorMin = Vector2.zero;
                rimRt.anchorMax = Vector2.one;
                rimRt.offsetMin = Vector2.zero;
                rimRt.offsetMax = Vector2.zero;
                rimImg = rimGo.GetComponent<UguiImage>();
                rimImg.sprite = _portraitFrameSprite;
                rimImg.type = UguiImage.Type.Simple;
                rimImg.preserveAspect = true;
                rimImg.color = Color.white;
                rimImg.raycastTarget = false;
            }

            return new UguiPortraitChrome
            {
                Container = rootRt,
                Halo = halo,
                Backdrop = back,
                CustomRim = rimImg,
                Photo = raw,
                AccentColor = ac
            };
        }

        /// <summary>
        /// Aplica tipografia de alto contraste global (branco puro / dourado / ciano + contorno + sombra profunda)
        /// em textos de chat UGUI.
        /// </summary>
        public static void StyleUguiText(Text text, bool isSpeaker = false, bool isHint = false, Color? colorOverride = null)
        {
            if (text == null) return;
            text.color = colorOverride ?? (isSpeaker ? SpeakerGoldText : (isHint ? HintIceText : BodyWhiteText));
            text.raycastTarget = false;

            var sh = text.GetComponent<Shadow>() ?? text.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.96f);
            sh.effectDistance = isHint ? new Vector2(1.1f, -1.1f) : new Vector2(1.6f, -1.6f);

            if (!isHint)
            {
                var ol = text.GetComponent<Outline>() ?? text.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.58f);
                ol.effectDistance = new Vector2(0.85f, -0.85f);
            }
        }

        /// <summary>
        /// Aplica o padrão visual GLOBAL AAA Cósmico-Obsidiana em QUALQUER caixa de chat/diálogo/sussurro UI Toolkit:
        /// anexa <c>GlobalCosmicChat.uss</c>, injeta camada Painter2D (<see cref="NextGenUpgradeCssVfx.PaintCosmicChatFrameVfx"/>)
        /// e a moldura 9-slice personalizada <c>dialogue_balloon_cosmic_frame</c>.
        /// </summary>
        public static UitkChatChrome ApplyToUitkBox(
            VisualElement box,
            VisualElement styleSheetHost = null,
            Color? accentPrimary = null,
            Color? accentSecondary = null,
            bool compact = false,
            Func<float> elapsedProvider = null)
        {
            var chrome = new UitkChatChrome
            {
                Box = box,
                AccentPrimary = accentPrimary ?? MentorAccentGold,
                AccentSecondary = accentSecondary ?? HeroAccentCyan
            };
            if (box == null) return chrome;

            var sheet = LoadStyleSheet();
            var host = styleSheetHost ?? box;
            if (sheet != null && !host.styleSheets.Contains(sheet))
                host.styleSheets.Add(sheet);
            if (sheet != null && host != box && !box.styleSheets.Contains(sheet))
                box.styleSheets.Add(sheet);

            box.AddToClassList(CosmicThemeApplier.SkipClass);
            box.AddToClassList(SolidTextBackdrop.SkipClass);
            box.AddToClassList("pd-cosmic-chat-box");
            if (compact) box.AddToClassList("pd-cosmic-chat-box--compact");

            // 1. Camada Painter2D CSS next-gen (sombra profunda externa + aura neon + varredura + estrelas nos cantos)
            var vfx = new VisualElement { name = "GlobalCosmicChatVfxLayer", pickingMode = PickingMode.Ignore };
            vfx.AddToClassList("pd-cosmic-chat-vfx-layer");
            vfx.generateVisualContent += ctx =>
            {
                float t = elapsedProvider != null ? elapsedProvider() : Time.unscaledTime;
                NextGenUpgradeCssVfx.PaintCosmicChatFrameVfx(
                    ctx.painter2D,
                    vfx.contentRect,
                    t,
                    chrome.AccentPrimary,
                    chrome.AccentSecondary,
                    chrome.Intensity);
            };
            box.Insert(0, vfx);
            chrome.VfxLayer = vfx;

            // 2. Moldura personalizada 9-slice (dialogue_balloon_cosmic_frame)
            EnsureCustomArtLoaded();
            if (_balloonFrameTex != null)
            {
                var frameArt = new VisualElement { name = "GlobalCosmicChatFrameArt", pickingMode = PickingMode.Ignore };
                frameArt.AddToClassList("pd-cosmic-chat-frame-art");
                if (compact) frameArt.AddToClassList("pd-cosmic-chat-frame-art--compact");
                frameArt.style.backgroundImage = new StyleBackground(_balloonFrameTex);
                frameArt.style.unitySliceLeft = Mathf.RoundToInt(_balloonFrameTex.width * 0.215f);
                frameArt.style.unitySliceRight = Mathf.RoundToInt(_balloonFrameTex.width * 0.215f);
                frameArt.style.unitySliceTop = Mathf.RoundToInt(_balloonFrameTex.height * 0.265f);
                frameArt.style.unitySliceBottom = Mathf.RoundToInt(_balloonFrameTex.height * 0.265f);
                frameArt.style.unitySliceScale = compact ? 0.19f : 0.25f;
                box.Insert(1, frameArt);
                chrome.FrameArtOverlay = frameArt;
            }

            return chrome;
        }

        /// <summary>
        /// Aplica o medalhão de perfil cósmico global (<c>dialogue_portrait_cosmic_frame</c>) sobre um container de retrato UITK.
        /// </summary>
        public static void ApplyToUitkPortrait(VisualElement portraitHost, VisualElement styleSheetHost = null)
        {
            if (portraitHost == null) return;
            var sheet = LoadStyleSheet();
            var host = styleSheetHost ?? portraitHost;
            if (sheet != null && !host.styleSheets.Contains(sheet))
                host.styleSheets.Add(sheet);

            portraitHost.AddToClassList(CosmicThemeApplier.SkipClass);
            portraitHost.AddToClassList("pd-cosmic-chat-portrait-shell");

            EnsureCustomArtLoaded();
            if (_portraitFrameTex != null && portraitHost.Q<VisualElement>("GlobalCosmicPortraitRim") == null)
            {
                var rim = new VisualElement { name = "GlobalCosmicPortraitRim", pickingMode = PickingMode.Ignore };
                rim.AddToClassList("pd-cosmic-chat-portrait-rim");
                rim.style.backgroundImage = new StyleBackground(_portraitFrameTex);
                rim.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                portraitHost.Add(rim);
            }
        }

        public static UguiImage CreateSlicedLayer(RectTransform parent, string name, Sprite sprite, Color color, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UguiImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            var img = go.GetComponent<UguiImage>();
            img.sprite = sprite;
            img.type = UguiImage.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Corpo preto profundo obsidiana 9-slice com efeito CSS de profundidade nas bordas
        /// (vinheta interna escura, bisel especular sutil ciano/dourado e leve reflexo vítreo superior).
        /// </summary>
        public static Sprite DeepBlackCssBodySprite
        {
            get
            {
                if (_deepBlackCssBodySprite != null) return _deepBlackCssBodySprite;
                const int n = 128;
                const float r = 20f;
                const float borderSlice = 34f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatDeepBlackCssBody"
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;
                    float cx = Mathf.Clamp(fx, r, n - r);
                    float cy = Mathf.Clamp(fy, r, n - r);
                    float dCorner = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                    float edgeDist = r - dCorner;

                    if (edgeDist <= -0.5f)
                    {
                        px[y * n + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float coverage = Mathf.Clamp01(edgeDist + 0.5f);
                    float distFromWall = Mathf.Min(Mathf.Min(fx, n - fx), Mathf.Min(fy, n - fy));
                    float wallInset = Mathf.Min(distFromWall, edgeDist);

                    float insetFactor = Mathf.Clamp01(wallInset / 26f);
                    float rf = Mathf.Lerp(2f, 8f, insetFactor);
                    float gf = Mathf.Lerp(4f, 11f, insetFactor);
                    float bf = Mathf.Lerp(8f, 18f, insetFactor);

                    float topRatio = Mathf.Clamp01((fy - (n * 0.55f)) / (n * 0.45f));
                    rf += topRatio * 4f;
                    gf += topRatio * 8f;
                    bf += topRatio * 14f;

                    float rimGlow = Mathf.Exp(-Mathf.Pow((wallInset - 1.4f) / 1.5f, 2f));
                    float bottomWeight = Mathf.Clamp01((24f - fy) / 24f);
                    rf += rimGlow * Mathf.Lerp(48f, 175f, bottomWeight);
                    gf += rimGlow * Mathf.Lerp(175f, 145f, bottomWeight);
                    bf += rimGlow * Mathf.Lerp(215f, 70f, bottomWeight);

                    float groove = Mathf.Exp(-Mathf.Pow((wallInset - 7f) / 5.5f, 2f));
                    rf *= (1f - groove * 0.72f);
                    gf *= (1f - groove * 0.72f);
                    bf *= (1f - groove * 0.65f);

                    byte cr = (byte)Mathf.Clamp(Mathf.RoundToInt(rf), 0, 255);
                    byte cg = (byte)Mathf.Clamp(Mathf.RoundToInt(gf), 0, 255);
                    byte cb = (byte)Mathf.Clamp(Mathf.RoundToInt(bf), 0, 255);
                    byte ca = (byte)Mathf.Clamp(Mathf.RoundToInt(coverage * 248f), 0, 255);
                    px[y * n + x] = new Color32(cr, cg, cb, ca);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _deepBlackCssBodySprite = Sprite.Create(
                    tex,
                    new Rect(0, 0, n, n),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(borderSlice, borderSlice, borderSlice, borderSlice));
                _deepBlackCssBodySprite.name = "PD_GlobalChatDeepBlackCssBody";
                return _deepBlackCssBodySprite;
            }
        }

        /// <summary>Sombra/aura externa suave 9-slice (simula CSS box-shadow com blur suave).</summary>
        public static Sprite DeepShadowSprite
        {
            get
            {
                if (_deepShadowSprite != null) return _deepShadowSprite;
                const int n = 96;
                const float pad = 30f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatDeepShadow"
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;
                    float cx = Mathf.Clamp(fx, pad, n - pad);
                    float cy = Mathf.Clamp(fy, pad, n - pad);
                    float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                    float t = Mathf.Clamp01(1f - d / pad);
                    float smooth = t * t * (3f - 2f * t);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(smooth * smooth * 255f), 0, 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _deepShadowSprite = Sprite.Create(
                    tex,
                    new Rect(0, 0, n, n),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(pad + 2f, pad + 2f, pad + 2f, pad + 2f));
                _deepShadowSprite.name = "PD_GlobalChatDeepShadow";
                return _deepShadowSprite;
            }
        }

        /// <summary>Linha horizontal degradê (intensa à esquerda sob o nome do falante, desvanece até a direita).</summary>
        public static Sprite DividerGradientSprite
        {
            get
            {
                if (_dividerGradientSprite != null) return _dividerGradientSprite;
                const int w = 64, h = 2;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatDividerGrad"
                };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t = (float)x / (w - 1);
                    float fade = Mathf.Pow(1f - t, 1.55f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(fade * 255f), 0, 255);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _dividerGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _dividerGradientSprite.name = "PD_GlobalChatDividerGrad";
                return _dividerGradientSprite;
            }
        }

        /// <summary>Retângulo arredondado 64×64 (raio 18) com 9-slice liso em qualquer proporção.</summary>
        public static Sprite RoundedSprite
        {
            get
            {
                if (_roundedSprite != null) return _roundedSprite;
                const int n = 64;
                const float r = 18f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatRounded"
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _roundedSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                _roundedSprite.name = "PD_GlobalChatRounded";
                return _roundedSprite;
            }
        }

        /// <summary>Borda arredondada VAZADA 64×64 (3 px de espessura, interior 100% transparente — impede preenchimento chapado).</summary>
        public static Sprite HollowBorderSprite
        {
            get
            {
                if (_hollowBorderSprite != null) return _hollowBorderSprite;
                const int n = 64;
                const float r = 18f;
                const float thickness = 3.2f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatHollowBorder"
                };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;
                    float cx = Mathf.Clamp(fx, r, n - r);
                    float cy = Mathf.Clamp(fy, r, n - r);
                    float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(cx, cy));
                    float outerMask = Mathf.Clamp01(r - d + 0.5f);
                    float distWall = Mathf.Min(Mathf.Min(fx, n - fx), Mathf.Min(fy, n - fy));
                    float inset = Mathf.Min(distWall, r - d);
                    float innerHole = Mathf.Clamp01((thickness - inset) + 0.5f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(outerMask * innerHole * 255f), 0, 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _hollowBorderSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
                _hollowBorderSprite.name = "PD_GlobalChatHollowBorder";
                return _hollowBorderSprite;
            }
        }

        /// <summary>Triângulo apontando para baixo (rabicho do balão de fala), com borda suavizada.</summary>
        public static Sprite TailTriangleSprite
        {
            get
            {
                if (_tailTriangleSprite != null) return _tailTriangleSprite;
                const int w = 64, h = 48;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "PD_GlobalChatTail"
                };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float t = (y + 0.5f) / h;
                    float tipX = w * 0.42f;
                    float left = Mathf.Lerp(tipX, 0f, t);
                    float right = Mathf.Lerp(tipX, w, t);
                    float dist = Mathf.Min(x + 0.5f - left, right - (x + 0.5f));
                    byte a = (byte)(Mathf.Clamp01(dist + 0.5f) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a);
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                _tailTriangleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 100f, 0, SpriteMeshType.FullRect);
                _tailTriangleSprite.name = "PD_GlobalChatTail";
                return _tailTriangleSprite;
            }
        }
    }
}
