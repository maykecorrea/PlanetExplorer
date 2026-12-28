using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>Texto do modal de entrada na party (vem dos catálogos de história; nada inventado aqui).</summary>
    public struct PartyJoinModalContent
    {
        public string Name;
        public string Title;
        public string SlotLabel;
        public string LoreLine;
        public string NextObjective;
        public bool LoreFromStoryData;
    }

    /// <summary>
    /// Modal AAA "NOVO PARCEIRO NO GRUPO": moldura chanfrada com fio duplo dourado, mapa estelar nos cantos,
    /// placa hexagonal superior, busto 3D pop-out ultrapassando a borda do retrato, hierarquia tipográfica dourado/ciano/marfim
    /// e botões inferiores largos ([Y] Ver Controle da IA em vidro escuro ciano + [Enter] Continuar em Ouro Solar).
    /// </summary>
    public sealed class PartyJoinModalPanel : MonoBehaviour
    {
        public const int SortingOrder = 280;

        private const float CardWidth = 1080f;
        private const float CardHeight = 544f;
        private const float PortraitWidth = 312f;
        private const float PortraitHeight = 390f;
        private const float PortraitPopOutPx = 28f;

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }

        public event Action ContinueClicked;
        public event Action OpenAiPanelClicked;

        private RectTransform _card;
        private CanvasGroup _group;
        private RawImage _portrait;
        private RectTransform _portraitRt;
        private Text _portraitFallback, _name, _title, _slot, _lore, _objective, _banner;
        private Image _glow;
        private float _anim;

        public void Build(Transform host)
        {
            if (Canvas != null) return;
            Canvas = PartyUiKit.CreateCanvas(host, "PartyJoinModalCanvas", SortingOrder);
            var root = PartyUiKit.Stretch(PartyUiKit.Rect(Canvas.transform, "JoinRoot"));
            _group = root.gameObject.AddComponent<CanvasGroup>();

            var dim = PartyUiKit.Solid(root, "Backdrop", new Color(0.012f, 0.018f, 0.032f, 0.78f));
            dim.raycastTarget = true; // bloqueia clique no mundo

            // Luz ambiente suave atrás do modal
            var backlightRt = PartyUiKit.Place(PartyUiKit.Rect(root, "SoftModalBacklight"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(CardWidth + 320f, CardHeight + 240f));
            var backlightImg = backlightRt.gameObject.AddComponent<Image>();
            backlightImg.sprite = ProceduralModalArt.BacklightSprite;
            backlightImg.raycastTarget = false;
            backlightImg.color = Color.white;

            _card = PartyUiKit.Place(PartyUiKit.Rect(root, "JoinCard"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(CardWidth, CardHeight));

            // Fundo obsidian + mapa estelar nos cantos + moldura dupla chanfrada + losangos nos meios
            var cardImg = PartyUiKit.Stretch(PartyUiKit.Rect(_card, "CardFrame")).gameObject.AddComponent<Image>();
            cardImg.sprite = ProceduralModalArt.CardFrameSprite;
            cardImg.raycastTarget = false;

            // Placa hexagonal superior: "NOVO PARCEIRO NO GRUPO" alinhada ao fio dourado da borda superior
            var bannerRt = PartyUiKit.Place(PartyUiKit.Rect(_card, "Banner"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -8f), new Vector2(476f, 54f));
            var bannerImg = bannerRt.gameObject.AddComponent<Image>();
            bannerImg.sprite = ProceduralModalArt.BannerPlaqueSprite;
            bannerImg.raycastTarget = false;

            _banner = PartyUiKit.Label(bannerRt, "BannerTxt",
                LocalizationCatalog.T("NOVO PARCEIRO NO GRUPO", "NEW PARTY MEMBER"),
                PartyUiKit.TitleFont, 21,
                new Color(0.93f, 0.85f, 0.69f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: true);
            _banner.verticalOverflow = VerticalWrapMode.Overflow;
            _banner.resizeTextForBestFit = true;
            _banner.resizeTextMinSize = 15;
            _banner.resizeTextMaxSize = 21;
            PartyUiKit.Stretch((RectTransform)_banner.transform, 34, 2, 34, 2);

            BuildPortraitColumn();
            BuildTextAndActionsColumn();

            bannerRt.SetAsLastSibling();
            Canvas.gameObject.SetActive(false);
        }

        private void BuildPortraitColumn()
        {
            var slot = PartyUiKit.Place(PartyUiKit.Rect(_card, "PortraitSlot"),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(56f, -12f), new Vector2(PortraitWidth, PortraitHeight));

            var glowRt = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Glow"), -16, -16, -16, -16);
            _glow = glowRt.gameObject.AddComponent<Image>();
            _glow.sprite = ProceduralModalArt.PortraitAuraSprite;
            _glow.raycastTarget = false;

            var backing = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Inner"), 8, 8, 8, 8);
            var backingImg = backing.gameObject.AddComponent<Image>();
            backingImg.sprite = ProceduralModalArt.PortraitBackingSprite;
            backingImg.raycastTarget = false;

            // Moldura dupla dourada do retrato atrás do recorte pop-out para o elmo ultrapassar o topo
            var slotFrame = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "SlotFrame"));
            var sfImg = slotFrame.gameObject.AddComponent<Image>();
            sfImg.sprite = ProceduralModalArt.PortraitFrameSprite;
            sfImg.raycastTarget = false;

            // Área mascarada exatamente dentro da linha interna nas laterais/base e +30 px acima do topo para o efeito pop-out
            var clipRt = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "PortraitClip"), 8, 8, 8, -30f);
            clipRt.gameObject.AddComponent<RectMask2D>();

            _portraitRt = PartyUiKit.Place(PartyUiKit.Rect(clipRt, "PortraitImage"),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -2f), new Vector2(404f, 404f));
            _portrait = _portraitRt.gameObject.AddComponent<RawImage>();
            _portrait.raycastTarget = false;

            _portraitFallback = PartyUiKit.Label(backing, "Initial", "", PartyUiKit.TitleFont, 110, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_portraitFallback.transform);
        }

        private void BuildTextAndActionsColumn()
        {
            var col = PartyUiKit.Stretch(PartyUiKit.Rect(_card, "TextColumn"), 408f, 42f, 54f, 64f);

            _slot = PartyUiKit.Label(col, "Slot", "", PartyUiKit.BodyFont, 17, new Color(0.50f, 0.92f, 0.98f), TextAnchor.UpperLeft, FontStyle.Bold);
            _slot.verticalOverflow = VerticalWrapMode.Overflow;
            TopRow((RectTransform)_slot.transform, 0f, 26f);

            _name = PartyUiKit.Label(col, "Name", "", PartyUiKit.TitleFont, 42, new Color(0.96f, 0.83f, 0.53f), TextAnchor.MiddleLeft, FontStyle.Bold);
            _name.verticalOverflow = VerticalWrapMode.Overflow;
            _name.resizeTextForBestFit = true;
            _name.resizeTextMinSize = 26;
            _name.resizeTextMaxSize = 42;
            TopRow((RectTransform)_name.transform, 28f, 58f);

            _title = PartyUiKit.Label(col, "Title", "", PartyUiKit.BodyFont, 22, new Color(0.87f, 0.75f, 0.54f), TextAnchor.UpperLeft, FontStyle.Normal);
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            TopRow((RectTransform)_title.transform, 90f, 32f);

            _lore = PartyUiKit.Label(col, "Lore", "", PartyUiKit.BodyFont, 19, new Color(0.94f, 0.92f, 0.87f), TextAnchor.UpperLeft, FontStyle.Italic);
            TopRow((RectTransform)_lore.transform, 132f, 66f);
            _lore.lineSpacing = 1.14f;

            var divider = PartyUiKit.Solid(col, "Divider", new Color(0.75f, 0.60f, 0.32f, 0.48f));
            TopRow((RectTransform)divider.transform, 208f, 1.5f);

            var objHdr = PartyUiKit.Label(col, "ObjHdr",
                LocalizationCatalog.T("PRÓXIMO OBJETIVO", "NEXT OBJECTIVE"),
                PartyUiKit.BodyFont, 14, new Color(0.82f, 0.67f, 0.39f), TextAnchor.UpperLeft, FontStyle.Bold);
            TopRow((RectTransform)objHdr.transform, 222f, 22f);

            _objective = PartyUiKit.Label(col, "Objective", "", PartyUiKit.BodyFont, 18, new Color(0.90f, 0.91f, 0.94f), TextAnchor.UpperLeft, FontStyle.Normal);
            TopRow((RectTransform)_objective.transform, 246f, 62f);
            _objective.lineSpacing = 1.14f;

            // Linha de botões largos no rodapé direito (alinhada ao print)
            var actions = PartyUiKit.Place(PartyUiKit.Rect(col, "Actions"),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 56f));
            var hl = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 18f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            BuildActionButton(actions, "BtnAi",
                LocalizationCatalog.T("Ver Controle da IA", "View AI Control"),
                PartyCompanionDirector.AiPanelKeyLabel,
                isGoldPrimary: false, liveRebindKey: true, () => OpenAiPanelClicked?.Invoke());
            BuildActionButton(actions, "BtnContinue",
                LocalizationCatalog.T("Continuar", "Continue"),
                "Enter",
                isGoldPrimary: true, liveRebindKey: false, () => ContinueClicked?.Invoke());
        }

        private static Button BuildActionButton(Transform parent, string name, string label, string keycapText,
            bool isGoldPrimary, bool liveRebindKey, Action onClick)
        {
            var rt = PartyUiKit.Rect(parent, name);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = isGoldPrimary ? ProceduralModalArt.GoldButtonSprite : ProceduralModalArt.GlassButtonSprite;
            bg.raycastTarget = true;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.10f, 1.07f, 0.98f, 1f);
            colors.pressedColor = new Color(0.84f, 0.80f, 0.74f, 1f);
            colors.selectedColor = Color.white;
            colors.colorMultiplier = 1.15f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var content = PartyUiKit.Stretch(PartyUiKit.Rect(rt, "Content"), 14f, 4f, 14f, 4f);
            var hl = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;

            // Keycap embutido dentro do botão ([Y] ou [Enter])
            float keyW = Mathf.Max(30f, 14f + keycapText.Length * 8.5f);
            float keyH = 28f;
            var keyRt = PartyUiKit.Rect(content, "Key_" + keycapText);
            keyRt.sizeDelta = new Vector2(keyW, keyH);
            var keyImg = keyRt.gameObject.AddComponent<Image>();
            keyImg.sprite = isGoldPrimary ? ProceduralModalArt.GoldKeycapSprite : ProceduralModalArt.DarkKeycapSprite;
            keyImg.type = Image.Type.Sliced;
            keyImg.raycastTarget = false;
            var keyTxt = PartyUiKit.Label(keyRt, "K", keycapText, PartyUiKit.BodyFont, 13,
                new Color(0.95f, 0.87f, 0.67f), TextAnchor.MiddleCenter, FontStyle.Bold, shadow: !isGoldPrimary);
            PartyUiKit.Stretch((RectTransform)keyTxt.transform, 4f, 1f, 4f, 1f);
            keyTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            keyTxt.verticalOverflow = VerticalWrapMode.Overflow;
            var kle = keyRt.gameObject.AddComponent<LayoutElement>();
            kle.preferredWidth = keyW;
            kle.preferredHeight = keyH;
            kle.minWidth = keyW;
            kle.minHeight = keyH;
            kle.flexibleWidth = 0f;
            if (liveRebindKey) keyRt.gameObject.AddComponent<PartyAiKeycapLive>();

            var txt = PartyUiKit.Label(content, "Label", label, PartyUiKit.BodyFont, isGoldPrimary ? 19 : 17,
                isGoldPrimary ? new Color(0.11f, 0.08f, 0.03f) : new Color(0.94f, 0.92f, 0.87f),
                TextAnchor.MiddleCenter, FontStyle.Bold, shadow: !isGoldPrimary);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 13;
            txt.resizeTextMaxSize = isGoldPrimary ? 19 : 17;
            var tle = txt.gameObject.AddComponent<LayoutElement>();
            tle.preferredHeight = 32f;
            tle.flexibleWidth = 0f;

            return btn;
        }

        private static void TopRow(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, -top);
            rt.sizeDelta = new Vector2(0f, height);
        }

        public void Show(PartyJoinModalContent c, Texture portrait)
        {
            _name.text = string.IsNullOrEmpty(c.Name) ? "" : c.Name.ToUpperInvariant();
            _title.text = c.Title ?? "";
            string defaultSlot = LocalizationCatalog.T("1º PARCEIRO", "1ST PARTNER");
            string joinedTag = LocalizationCatalog.T("ENTROU NO GRUPO", "JOINED THE PARTY");
            _slot.text = $"{(string.IsNullOrEmpty(c.SlotLabel) ? defaultSlot : c.SlotLabel).ToUpperInvariant()}  ·  {joinedTag}";
            _lore.text = string.IsNullOrEmpty(c.LoreLine) ? "" : $"“{c.LoreLine}”";
            _objective.text = c.NextObjective ?? "";

            Texture effectivePortrait = portrait;
            if (effectivePortrait == null && !string.IsNullOrEmpty(c.Name) &&
                c.Name.IndexOf("Valerius", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string cutName = CharacterPortraitCatalog.AssetNameForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId) + "_cut";
                effectivePortrait = Resources.Load<Texture2D>("Textures/UI/Portraits/Cutout/" + cutName)
                    ?? (Texture)Resources.Load<Texture2D>(CharacterPortraitCatalog.ResourcePathForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId));
            }

            _portrait.texture = effectivePortrait;
            _portrait.color = effectivePortrait != null ? Color.white : Color.clear;
            _portraitFallback.text = effectivePortrait != null ? "" : (string.IsNullOrEmpty(c.Name) ? "?" : c.Name.Substring(0, 1));

            if (_portraitRt != null && effectivePortrait != null && effectivePortrait.height > 0)
            {
                float aspect = effectivePortrait.width / (float)effectivePortrait.height;
                float targetH = 404f;
                float targetW = Mathf.Max(PortraitWidth - 14f, targetH * aspect);
                _portraitRt.sizeDelta = new Vector2(targetW, targetH);
            }

            IsOpen = true;
            _anim = 0f;
            Canvas.gameObject.SetActive(true);
            if (_card != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_card);
            ApplyAnim(0f);
            PartyUiInputGate.Set("join-modal", true);
            PlanetDiscover.Presentation.Audio.SfxBus.RaisePanel("party_join", true);
        }

        public void Hide()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Canvas.gameObject.SetActive(false);
            PartyUiInputGate.Set("join-modal", false);
        }

        /// <summary>Entrada: fade + escala 0,92→1 (0,28 s) e halo suave atrás do retrato.</summary>
        public void ApplyAnim(float dt)
        {
            _anim += dt;
            float t = Mathf.Clamp01(_anim / 0.28f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            if (_group != null) _group.alpha = e;
            if (_card != null) _card.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            if (_glow != null) _glow.color = new Color(1f, 0.90f, 0.65f, 0.32f + 0.22f * (0.5f + 0.5f * Mathf.Sin(_anim * 2.2f)));
        }

        private void Update()
        {
            if (!IsOpen) return;
            ApplyAnim(Time.unscaledDeltaTime);
            if (_anim < 0.2f) return; // evita que o mesmo Enter que fechou o diálogo feche o modal
            if (PartyCompanionDirector.WasAiPanelKeyPressed()) { OpenAiPanelClicked?.Invoke(); return; }
            if (DesktopInputRouter.WasInteractOrConfirmPressed() || DesktopInputRouter.WasCloseModalPressed())
                ContinueClicked?.Invoke();
        }

        private void OnDisable()
        {
            if (IsOpen) PartyUiInputGate.Set("join-modal", false);
        }

        /// <summary>Gerador procedural em memória (uma vez por sessão) fiel à geometria chanfrada e mapa estelar do modal.</summary>
        private static class ProceduralModalArt
        {
            private static Sprite _backlight;
            private static Sprite _cardFrame;
            private static Sprite _bannerPlaque;
            private static Sprite _portraitAura;
            private static Sprite _portraitBacking;
            private static Sprite _portraitFrame;
            private static Sprite _glassButton;
            private static Sprite _goldButton;
            private static Sprite _darkKeycap;
            private static Sprite _goldKeycap;

            public static Sprite BacklightSprite => _backlight != null ? _backlight : (_backlight = MakeBacklight());
            public static Sprite CardFrameSprite => _cardFrame != null ? _cardFrame : (_cardFrame = MakeCardFrame(1080, 544));
            public static Sprite BannerPlaqueSprite => _bannerPlaque != null ? _bannerPlaque : (_bannerPlaque = MakeBannerPlaque(476, 54));
            public static Sprite PortraitAuraSprite => _portraitAura != null ? _portraitAura : (_portraitAura = MakePortraitAura(128, 128));
            public static Sprite PortraitBackingSprite => _portraitBacking != null ? _portraitBacking : (_portraitBacking = MakePortraitBacking(298, 376));
            public static Sprite PortraitFrameSprite => _portraitFrame != null ? _portraitFrame : (_portraitFrame = MakePortraitFrame(312, 390));
            public static Sprite GlassButtonSprite => _glassButton != null ? _glassButton : (_glassButton = MakeButton(296, 54, goldPrimary: false));
            public static Sprite GoldButtonSprite => _goldButton != null ? _goldButton : (_goldButton = MakeButton(296, 54, goldPrimary: true));
            public static Sprite DarkKeycapSprite => _darkKeycap != null ? _darkKeycap : (_darkKeycap = MakeKeycap(44, 28, goldStyle: false));
            public static Sprite GoldKeycapSprite => _goldKeycap != null ? _goldKeycap : (_goldKeycap = MakeKeycap(44, 28, goldStyle: true));

            private static Sprite FinishSprite(Texture2D tex, Color32[] buf, Vector4? border = null)
            {
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.SetPixels32(buf);
                tex.Apply(false, true);
                var sp = border.HasValue
                    ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border.Value)
                    : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sp.hideFlags = HideFlags.HideAndDontSave;
                return sp;
            }

            private static Texture2D Alloc(int w, int h, out Color32[] buf)
            {
                buf = new Color32[w * h];
                return new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            }

            private static float ChamferBoxSdf(float px, float py, float halfW, float halfH, float chamfer)
            {
                float ax = Mathf.Abs(px);
                float ay = Mathf.Abs(py);
                float dx = ax - halfW;
                float dy = ay - halfH;
                float dBox = Mathf.Max(dx, dy);
                float dDiag = (ax + ay - (halfW + halfH - chamfer)) * 0.70710678f;
                return Mathf.Max(dBox, dDiag);
            }

            private static float HexPlaqueSdf(float px, float py, float halfW, float halfH, float tipSlopeX)
            {
                float ax = Mathf.Abs(px);
                float ay = Mathf.Abs(py);
                float dVert = ay - halfH;
                float edgeX = halfW - tipSlopeX * (ay / Mathf.Max(1f, halfH));
                float dSide = (ax - edgeX) * 0.76f;
                return Mathf.Max(dVert, dSide);
            }

            private static Color32 Blend(Color32 dst, Color src)
            {
                float sa = Mathf.Clamp01(src.a);
                if (sa <= 0.001f) return dst;
                float da = dst.a / 255f;
                float outA = sa + da * (1f - sa);
                if (outA <= 0.001f) return new Color32(0, 0, 0, 0);
                float r = (src.r * sa + (dst.r / 255f) * da * (1f - sa)) / outA;
                float g = (src.g * sa + (dst.g / 255f) * da * (1f - sa)) / outA;
                float b = (src.b * sa + (dst.b / 255f) * da * (1f - sa)) / outA;
                return new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
            }

            private static void DrawAaLine(Color32[] buf, int w, int h, float x0, float y0, float x1, float y1, Color col, float halfWidth = 0.75f, Func<int, int, bool> clip = null)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - halfWidth - 2f));
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + halfWidth + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - halfWidth - 2f));
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + halfWidth + 2f));
                float vx = x1 - x0, vy = y1 - y0;
                float len2 = vx * vx + vy * vy;
                if (len2 < 0.0001f) return;

                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    if (clip != null && !clip(x, y)) continue;
                    float t = Mathf.Clamp01(((x - x0) * vx + (y - y0) * vy) / len2);
                    float d = Mathf.Sqrt((x - (x0 + t * vx)) * (x - (x0 + t * vx)) + (y - (y0 + t * vy)) * (y - (y0 + t * vy)));
                    float a = Mathf.Clamp01(halfWidth + 0.65f - d) * col.a;
                    if (a > 0.004f) buf[y * w + x] = Blend(buf[y * w + x], new Color(col.r, col.g, col.b, a));
                }
            }

            private static void DrawCircleRing(Color32[] buf, int w, int h, float cx, float cy, float radius, Color col, float halfWidth = 0.65f, bool dashed = false, Func<int, int, bool> clip = null)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 3f));
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 3f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 3f));
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 3f));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    if (clip != null && !clip(x, y)) continue;
                    float dx = x - cx, dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(dist - radius);
                    if (d > halfWidth + 1f) continue;
                    if (dashed)
                    {
                        float ang = Mathf.Atan2(dy, dx);
                        if (Mathf.Sin(ang * 36f) < -0.1f) continue;
                    }
                    float a = Mathf.Clamp01(halfWidth + 0.6f - d) * col.a;
                    if (a > 0.004f) buf[y * w + x] = Blend(buf[y * w + x], new Color(col.r, col.g, col.b, a));
                }
            }

            private static void DrawStarDot(Color32[] buf, int w, int h, float cx, float cy, float r, Color col, Func<int, int, bool> clip = null)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r - 2f));
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r - 2f));
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 2f));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    if (clip != null && !clip(x, y)) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01(1f - d / r) * col.a;
                    if (a > 0.004f) buf[y * w + x] = Blend(buf[y * w + x], new Color(col.r, col.g, col.b, a));
                }
            }

            private static void DrawDiamond(Color32[] buf, int w, int h, float cx, float cy, float size, Color fill, Color stroke)
            {
                int r = Mathf.CeilToInt(size + 3f);
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r));
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r));
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float d = (Mathf.Abs(x - cx) + Mathf.Abs(y - cy)) * 0.70710678f - size;
                    if (d < 1.2f)
                    {
                        float fillA = Mathf.Clamp01(0.5f - d);
                        if (fillA > 0f) buf[y * w + x] = Blend(buf[y * w + x], new Color(fill.r, fill.g, fill.b, fill.a * fillA));
                        float rimA = Mathf.Clamp01(1.1f - Mathf.Abs(d));
                        if (rimA > 0f) buf[y * w + x] = Blend(buf[y * w + x], new Color(stroke.r, stroke.g, stroke.b, stroke.a * rimA));
                    }
                }
            }

            private static Sprite MakeBacklight()
            {
                const int S = 160;
                var tex = Alloc(S, S, out var buf);
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float nx = (x + 0.5f) / S * 2f - 1f;
                    float ny = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx * 0.9f + ny * ny * 1.15f);
                    float falloff = Mathf.Pow(Mathf.Clamp01(1f - d), 2.3f);
                    float warmShift = Mathf.Clamp01(nx * 0.5f + 0.5f);
                    Color c = Color.Lerp(new Color(0.14f, 0.34f, 0.48f, 0.22f), new Color(0.75f, 0.55f, 0.22f, 0.20f), warmShift * 0.55f);
                    c.a *= falloff;
                    buf[y * S + x] = Blend(default, c);
                }
                return FinishSprite(tex, buf);
            }

            private static Sprite MakeCardFrame(int w, int h)
            {
                var tex = Alloc(w, h, out var buf);
                float hw = w * 0.5f - 8f;
                float hh = h * 0.5f - 8f;
                float chamfer = 18f;
                float cx0 = w * 0.5f, cy0 = h * 0.5f;

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x - cx0;
                    float py = y - cy0;
                    float dOuter = ChamferBoxSdf(px, py, hw, hh, chamfer);
                    if (dOuter > 3.5f) continue;

                    // Fundo vidro obsidian escuro com leve brilho quente na direita e vinheta suave
                    float u = x / (float)w;
                    float v = y / (float)h;
                    float radialRight = Mathf.Exp(-((u - 0.64f) * (u - 0.64f) * 3.5f + (v - 0.55f) * (v - 0.55f) * 4.5f));
                    Color bg = new Color(
                        Mathf.Lerp(0.042f, 0.088f, radialRight * 0.6f + v * 0.12f),
                        Mathf.Lerp(0.056f, 0.084f, radialRight * 0.4f + v * 0.16f),
                        Mathf.Lerp(0.085f, 0.112f, (1f - u) * 0.22f + v * 0.18f),
                        0.965f);

                    float fillMask = Mathf.Clamp01(0.7f - dOuter);
                    Color32 pixel = Blend(default, new Color(bg.r, bg.g, bg.b, bg.a * fillMask));

                    // Linha dourada externa (~2 px)
                    float outerRing = Mathf.Clamp01(1.35f - Mathf.Abs(dOuter));
                    if (outerRing > 0f)
                    {
                        float spec = 0.72f + 0.28f * v;
                        pixel = Blend(pixel, new Color(0.82f * spec, 0.67f * spec, 0.36f * spec, outerRing));
                    }

                    // Linha dourada interna fina (~1 px, offset 7 px para dentro)
                    float dInner = ChamferBoxSdf(px, py, hw - 7f, hh - 7f, chamfer - 3f);
                    float innerRing = Mathf.Clamp01(0.95f - Mathf.Abs(dInner));
                    if (innerRing > 0f)
                        pixel = Blend(pixel, new Color(0.56f, 0.45f, 0.24f, 0.85f * innerRing));

                    buf[y * w + x] = pixel;
                }

                bool InsideInnerClip(int x, int y) => ChamferBoxSdf(x - cx0, y - cy0, hw - 9f, hh - 9f, chamfer - 4f) < 0f;

                // Mapa estelar sutil no canto superior direito e canto inferior esquerdo
                Color astCol = new Color(0.84f, 0.70f, 0.40f, 0.16f);
                Color astDashed = new Color(0.84f, 0.70f, 0.40f, 0.20f);
                DrawAstrolabeCluster(buf, w, h, w - 72f, h - 62f, astCol, astDashed, InsideInnerClip);
                DrawAstrolabeCluster(buf, w, h, 78f, 66f, new Color(0.84f, 0.70f, 0.40f, 0.13f), new Color(0.84f, 0.70f, 0.40f, 0.16f), InsideInnerClip);

                // Pequenos losangos dourados no meio das bordas esquerda, direita e inferior
                Color dFill = new Color(0.08f, 0.10f, 0.14f, 1f);
                Color dRim = new Color(0.85f, 0.70f, 0.38f, 1f);
                DrawDiamond(buf, w, h, cx0, 8f, 5.5f, dFill, dRim);
                DrawDiamond(buf, w, h, 8f, cy0, 5.5f, dFill, dRim);
                DrawDiamond(buf, w, h, w - 8f, cy0, 5.5f, dFill, dRim);

                return FinishSprite(tex, buf);
            }

            private static void DrawAstrolabeCluster(Color32[] buf, int w, int h, float cx, float cy, Color ringCol, Color dashCol, Func<int, int, bool> clip)
            {
                DrawCircleRing(buf, w, h, cx, cy, 46f, ringCol, 0.6f, dashed: false, clip: clip);
                DrawCircleRing(buf, w, h, cx, cy, 78f, dashCol, 0.6f, dashed: true, clip: clip);
                DrawCircleRing(buf, w, h, cx, cy, 114f, ringCol, 0.55f, dashed: false, clip: clip);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * (Mathf.PI * 2f / 12f);
                    DrawAaLine(buf, w, h, cx + Mathf.Cos(a) * 34f, cy + Mathf.Sin(a) * 34f,
                        cx + Mathf.Cos(a) * 124f, cy + Mathf.Sin(a) * 124f,
                        new Color(ringCol.r, ringCol.g, ringCol.b, ringCol.a * 0.75f), 0.45f, clip);
                }
                Vector2[] stars =
                {
                    new Vector2(cx - 58f, cy + 28f), new Vector2(cx - 22f, cy - 8f),
                    new Vector2(cx + 16f, cy - 34f), new Vector2(cx - 40f, cy - 52f),
                    new Vector2(cx + 38f, cy + 18f)
                };
                for (int i = 0; i < stars.Length - 1; i++)
                    DrawAaLine(buf, w, h, stars[i].x, stars[i].y, stars[i + 1].x, stars[i + 1].y,
                        new Color(ringCol.r, ringCol.g, ringCol.b, 0.22f), 0.55f, clip);
                foreach (var s in stars)
                    DrawStarDot(buf, w, h, s.x, s.y, 2.4f, new Color(0.95f, 0.82f, 0.50f, 0.42f), clip);
            }

            private static Sprite MakeBannerPlaque(int w, int h)
            {
                var tex = Alloc(w, h, out var buf);
                float cx0 = w * 0.5f, cy0 = h * 0.5f;
                float hw = w * 0.5f - 10f;
                float hh = h * 0.5f - 3f;

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x - cx0, py = y - cy0;
                    float d = HexPlaqueSdf(px, py, hw, hh, 24f);
                    if (d > 2.5f) continue;

                    float v = y / (float)h;
                    float centerGlow = Mathf.Exp(-Mathf.Pow(px / (hw * 0.75f), 2f));
                    Color fill = new Color(
                        Mathf.Lerp(0.08f, 0.16f, centerGlow) + 0.02f * v,
                        Mathf.Lerp(0.068f, 0.125f, centerGlow) + 0.015f * v,
                        Mathf.Lerp(0.052f, 0.082f, centerGlow),
                        0.98f);
                    Color32 pxCol = Blend(default, new Color(fill.r, fill.g, fill.b, fill.a * Mathf.Clamp01(0.7f - d)));

                    float dIn = HexPlaqueSdf(px, py, hw - 5f, hh - 4.5f, 20f);
                    float inRing = Mathf.Clamp01(0.9f - Mathf.Abs(dIn));
                    if (inRing > 0f) pxCol = Blend(pxCol, new Color(0.55f, 0.44f, 0.23f, 0.85f * inRing));

                    float outRing = Mathf.Clamp01(1.3f - Mathf.Abs(d));
                    if (outRing > 0f)
                    {
                        float spec = 0.78f + 0.22f * v;
                        pxCol = Blend(pxCol, new Color(0.84f * spec, 0.69f * spec, 0.39f * spec, outRing));
                    }
                    buf[y * w + x] = pxCol;
                }

                Color dFill = new Color(0.10f, 0.09f, 0.07f, 1f);
                Color dRim = new Color(0.86f, 0.72f, 0.41f, 1f);
                DrawDiamond(buf, w, h, 10f, cy0, 4.5f, dFill, dRim);
                DrawDiamond(buf, w, h, w - 10f, cy0, 4.5f, dFill, dRim);

                return FinishSprite(tex, buf);
            }

            private static Sprite MakePortraitAura(int w, int h)
            {
                var tex = Alloc(w, h, out var buf);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float d = Mathf.Max(0f, Mathf.Sqrt(nx * nx + ny * ny) - 0.65f) / 0.35f;
                    float a = Mathf.Clamp01(1f - d) * 0.42f;
                    buf[y * w + x] = Blend(default, new Color(0.42f, 0.76f, 0.88f, a));
                }
                return FinishSprite(tex, buf);
            }

            private static Sprite MakePortraitBacking(int w, int h)
            {
                var tex = Alloc(w, h, out var buf);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float v = (y + 0.5f) / h;
                    float dCenter = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) * 1.6f + (v - 0.58f) * (v - 0.58f) * 1.1f);
                    float glow = Mathf.Exp(-dCenter * dCenter * 4.5f);
                    Color c = new Color(
                        Mathf.Lerp(0.032f, 0.088f, glow),
                        Mathf.Lerp(0.042f, 0.118f, glow),
                        Mathf.Lerp(0.065f, 0.155f, glow),
                        0.98f);
                    buf[y * w + x] = Blend(default, c);
                }
                return FinishSprite(tex, buf);
            }

            private static Sprite MakePortraitFrame(int w, int h)
            {
                var tex = Alloc(w, h, out var buf);
                float cx0 = w * 0.5f, cy0 = h * 0.5f;
                float hw = w * 0.5f - 2f, hh = h * 0.5f - 2f;

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x - cx0, py = y - cy0;
                    float dOuter = Mathf.Max(Mathf.Abs(px) - hw, Mathf.Abs(py) - hh);
                    float dInner = Mathf.Max(Mathf.Abs(px) - (hw - 6f), Mathf.Abs(py) - (hh - 6f));
                    Color32 pxCol = default;
                    float outRing = Mathf.Clamp01(1.35f - Mathf.Abs(dOuter));
                    if (outRing > 0f)
                        pxCol = Blend(pxCol, new Color(0.84f, 0.69f, 0.39f, outRing));
                    float inRing = Mathf.Clamp01(0.95f - Mathf.Abs(dInner));
                    if (inRing > 0f)
                        pxCol = Blend(pxCol, new Color(0.58f, 0.47f, 0.25f, 0.90f * inRing));
                    buf[y * w + x] = pxCol;
                }

                // Cantoneiras internas sutis (estilo moldura dupla do print)
                Color cornerCol = new Color(0.86f, 0.72f, 0.42f, 0.95f);
                foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                {
                    float cx = cx0 + sx * (hw - 8f);
                    float cy = cy0 + sy * (hh - 8f);
                    DrawAaLine(buf, w, h, cx, cy, cx - sx * 12f, cy, cornerCol, 0.85f);
                    DrawAaLine(buf, w, h, cx, cy, cx, cy - sy * 12f, cornerCol, 0.85f);
                }

                return FinishSprite(tex, buf);
            }

            private static Sprite MakeButton(int w, int h, bool goldPrimary)
            {
                var tex = Alloc(w, h, out var buf);
                float cx0 = w * 0.5f, cy0 = h * 0.5f;
                float hw = w * 0.5f - 3f, hh = h * 0.5f - 3f;

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = x - cx0, py = y - cy0;
                    float d = ChamferBoxSdf(px, py, hw, hh, 5f);
                    if (d > 3.5f) continue;

                    float u = x / (float)w;
                    float v = y / (float)h;
                    Color32 pxCol = default;
                    float fillA = Mathf.Clamp01(0.7f - d);

                    if (goldPrimary)
                    {
                        // Gradiente metálico Ouro Solar quente
                        float sheen = Mathf.Exp(-Mathf.Pow((u - 0.48f) * 2.1f, 2f));
                        Color top = new Color(0.92f, 0.80f, 0.50f);
                        Color mid = new Color(0.77f, 0.61f, 0.29f);
                        Color bot = new Color(0.54f, 0.41f, 0.16f);
                        Color fill = v > 0.5f
                            ? Color.Lerp(mid, top, (v - 0.5f) * 2f)
                            : Color.Lerp(bot, mid, v * 2f);
                        fill += new Color(0.09f, 0.08f, 0.04f, 0f) * sheen;
                        fill.a = 0.99f * fillA;
                        pxCol = Blend(pxCol, fill);

                        if (d < -0.5f && d > -2.5f && v > 0.65f)
                            pxCol = Blend(pxCol, new Color(1f, 0.95f, 0.78f, 0.42f));

                        float rim = Mathf.Clamp01(1.3f - Mathf.Abs(d));
                        if (rim > 0f)
                            pxCol = Blend(pxCol, new Color(0.95f, 0.82f, 0.48f, rim));
                    }
                    else
                    {
                        // Vidro escuro obsidian com sutil brilho ciano inferior
                        Color top = new Color(0.095f, 0.118f, 0.158f);
                        Color bot = new Color(0.045f, 0.058f, 0.086f);
                        Color fill = Color.Lerp(bot, top, v);
                        float cyanCenter = Mathf.Exp(-Mathf.Pow((u - 0.5f) * 3.0f, 2f)) * Mathf.Exp(-Mathf.Pow(v * 5.2f, 2f));
                        fill += new Color(0.10f, 0.34f, 0.44f) * cyanCenter;
                        fill.a = 0.95f * fillA;
                        pxCol = Blend(pxCol, fill);

                        float rim = Mathf.Clamp01(1.15f - Mathf.Abs(d));
                        if (rim > 0f)
                        {
                            Color border = Color.Lerp(new Color(0.48f, 0.43f, 0.34f), new Color(0.32f, 0.78f, 0.92f), cyanCenter * 1.4f);
                            pxCol = Blend(pxCol, new Color(border.r, border.g, border.b, rim * 0.92f));
                        }
                    }

                    buf[y * w + x] = pxCol;
                }
                return FinishSprite(tex, buf);
            }

            private static Sprite MakeKeycap(int w, int h, bool goldStyle)
            {
                var tex = Alloc(w, h, out var buf);
                float cx0 = w * 0.5f, cy0 = h * 0.5f;
                float hw = w * 0.5f - 1.5f, hh = h * 0.5f - 1.5f;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = ChamferBoxSdf(x - cx0, y - cy0, hw, hh, 3.5f);
                    if (d > 1.5f) continue;
                    Color fill = goldStyle ? new Color(0.16f, 0.12f, 0.06f, 0.94f) : new Color(0.08f, 0.09f, 0.12f, 0.92f);
                    Color rim = goldStyle ? new Color(0.45f, 0.35f, 0.17f, 0.95f) : new Color(0.58f, 0.50f, 0.35f, 0.85f);
                    Color32 px = Blend(default, new Color(fill.r, fill.g, fill.b, fill.a * Mathf.Clamp01(0.7f - d)));
                    float rA = Mathf.Clamp01(1.05f - Mathf.Abs(d));
                    if (rA > 0f) px = Blend(px, new Color(rim.r, rim.g, rim.b, rim.a * rA));
                    buf[y * w + x] = px;
                }
                return FinishSprite(tex, buf, new Vector4(8f, 8f, 8f, 8f));
            }
        }
    }
}
