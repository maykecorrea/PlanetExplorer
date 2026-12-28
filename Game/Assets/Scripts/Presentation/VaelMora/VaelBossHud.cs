using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD do Vael (VAEL_DESIGN.md §UI/UX): título serifado em caixa alta espaçada, barra de HP ~55% com moldura de bronze e
    /// pontas de ponteiro, gradiente carmesim→âmbar, barra fantasma (0,4 s), losangos em 65%/25% (sem barra de postura: Consistência),
    /// medalhão astrolábio com 3 perfis + anel do Especial, meia-lua violeta de feixe fora da câmera, Dilatação Temporal
    /// (vinheta + ampulheta partida) e legendas no terço inferior.
    /// </summary>
    public sealed class VaelBossHud : MonoBehaviour
    {
        public static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f), Amber = new Color(1f, 0.62f, 0.18f), Violet = new Color(0.66f, 0.38f, 1f),
            Crimson = new Color(0.62f, 0.06f, 0.10f), Ice = new Color(0.62f, 0.86f, 1f), Bronze = new Color(0.55f, 0.40f, 0.22f);
        public const float BarWidthFraction = 0.31f;

        private Canvas _canvas; private RectTransform _root;
        private Image _hp, _ghost, _special, _vignette, _hourglass, _subBg, _faceL, _faceC, _faceR, _warn;
        private GlobalCosmicChatTheme.UguiChatChrome _subChrome;
        private GlobalCosmicChatTheme.UguiPortraitChrome _subPortraitChrome;
        private RawImage _subPortrait;
        private Text _title, _sub;
        private float _subT, _warnT;
        private Color _hourglassTint;
        private static Sprite _white, _disc, _ring, _diamond, _halfMoon;
        public string LastSubtitle { get; private set; }
        public bool WarningVisible => _warnT > 0f;
        public float GhostFill => _ghost != null ? _ghost.fillAmount : 0f;
        public float HpFill => _hp != null ? _hp.fillAmount : 0f;
        public bool Visible { get; private set; }

        public static VaelBossHud Create(Camera cam)
        {
            var go = new GameObject("Vael_HUD");
            var h = go.AddComponent<VaelBossHud>(); h.Build(cam); return h;
        }

        static Sprite MakeSprite(int n, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f; px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha(u, v)))); }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Sprites()
        {
            if (_white != null) return;
            _white = MakeSprite(4, (u, v) => 1f);
            _disc = MakeSprite(64, (u, v) => (1f - Mathf.Sqrt(u * u + v * v)) * 24f);
            _ring = MakeSprite(128, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return (0.06f - Mathf.Abs(r - 0.9f)) * 40f; });
            _diamond = MakeSprite(32, (u, v) => (1f - (Mathf.Abs(u) + Mathf.Abs(v))) * 12f);
            _halfMoon = MakeSprite(128, (u, v) => { float r = Mathf.Sqrt(u * u + (v + 0.6f) * (v + 0.6f)); return ((0.12f - Mathf.Abs(r - 0.95f)) * 25f) * (v > -0.6f ? 1f : 0f); });
        }

        Image Img(string name, Transform parent, Sprite s, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var i = go.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = false; return i;
        }

        Text Txt(string name, Transform parent, Font f, int size, Color c, TextAnchor a, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.AddComponent<Text>(); t.font = f; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        private void Build(Camera cam)
        {
            Sprites();
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = null;
            _canvas.sortingOrder = 105;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)transform;
            var title = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var body = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            float half = BarWidthFraction * 0.5f;
            // vinheta da Dilatação (atrás de tudo)
            _vignette = Img("DilationVignette", transform, MakeSprite(128, (u, v) => Mathf.SmoothStep(0.55f, 1.25f, Mathf.Sqrt(u * u + v * v))), new Color(0.45f, 0.35f, 1f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // título centralizado com contraste AAA
            _title = Txt("Title", transform, title, 22, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f - half, 1f), new Vector2(0.5f + half, 1f), new Vector2(0, -48), new Vector2(0, -18));
            _title.horizontalOverflow = HorizontalWrapMode.Wrap;
            _title.verticalOverflow = VerticalWrapMode.Truncate;
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 12;
            _title.resizeTextMaxSize = 22;
            _title.text = Spaced(LocalizationCatalog.T("VAEL — O MESTRE DO TEMPO", "VAEL — MASTER OF TIME", GameSettingsManager.CurrentLanguage));
            VaelMoraBossHudLayout.StyleBossTitle(_title, Gold);
            // barra de HP (31% da largura = ~595px; com pontas de bronze ~735px, imponente e com folga ampla para Party e Minimapa)
            var frame = Img("HpFrame", transform, _white, new Color(0, 0, 0, 0), new Vector2(0.5f - half, 1f), new Vector2(0.5f + half, 1f), new Vector2(0, -82), new Vector2(0, -58));
            Img("HpBack", frame.transform, _white, new Color(0.05f, 0.03f, 0.04f, 0.94f), Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(0, 0));
            _ghost = Img("HpGhost", frame.transform, _white, new Color(1f, 0.93f, 0.75f, 0.85f), Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            _ghost.type = Image.Type.Filled; _ghost.fillMethod = Image.FillMethod.Horizontal; _ghost.fillAmount = 1f;
            _hp = Img("HpFill", frame.transform, GradientSprite(), Color.white, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            _hp.type = Image.Type.Filled; _hp.fillMethod = Image.FillMethod.Horizontal; _hp.fillAmount = 1f;
            Img("HpGlassSheen", frame.transform, VaelMoraBossHudLayout.GetGlassSheenSprite(), Color.white, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            var frameArt = ArtSprite(FrameArt, FrameBorderPx);
            var fa = Img("HpFrameArt", frame.transform, frameArt ?? _white, frameArt != null ? Color.white : Bronze, Vector2.zero, Vector2.one,
                new Vector2(-FrameBorderPx.x, -FrameBorderPx.y) / FrameArtScale, new Vector2(FrameBorderPx.z, FrameBorderPx.w) / FrameArtScale);
            if (frameArt != null) { fa.type = Image.Type.Sliced; fa.pixelsPerUnitMultiplier = FrameArtScale; fa.fillCenter = true; }
            var diamond = ArtSprite(DiamondArt, Vector4.zero);
            foreach (var f in new[] { VaelBossFight.SpecialTrigger1, VaelBossFight.SpecialTrigger2 })
                Img("Diamond_" + Mathf.RoundToInt(f * 100), frame.transform, diamond ?? _diamond, diamond != null ? Color.white : Gold, new Vector2(f, 1f), new Vector2(f, 1f), new Vector2(-9, -4), new Vector2(9, 20));
            // medalhão astrolábio do Mayke (3 faces; acoplado à esquerda da ponta do ponteiro, com folga ampla do cartão do herói!)
            var medArt = ArtSprite(MedallionArt, Vector4.zero);
            var med = Img("Medallion", transform, medArt ?? _disc, medArt != null ? Color.white : new Color(0.22f, 0.15f, 0.08f, 0.95f), new Vector2(0.5f - half, 1f), new Vector2(0.5f - half, 1f), new Vector2(-172, -118), new Vector2(-76, -22));
            _special = Img("SpecialCharge", med.transform, _ring, Amber, Vector2.zero, Vector2.one, new Vector2(-8, -8), new Vector2(8, 8));
            _special.type = Image.Type.Filled; _special.fillMethod = Image.FillMethod.Radial360; _special.fillOrigin = 2; _special.fillAmount = 0f;
            // brilho sobre cada face da arte: Passado (esq., dourado), Presente (centro, âmbar), Futuro (dir., violeta)
            _faceL = Img("Face_Passado", med.transform, _disc, Clear(Gold), new Vector2(FaceU[0], FaceV), new Vector2(FaceU[0], FaceV), new Vector2(-11, -13), new Vector2(11, 13));
            _faceC = Img("Face_Presente", med.transform, _disc, Clear(Amber), new Vector2(FaceU[1], FaceV), new Vector2(FaceU[1], FaceV), new Vector2(-11, -13), new Vector2(11, 13));
            _faceR = Img("Face_Futuro", med.transform, _disc, Clear(Violet), new Vector2(FaceU[2], FaceV), new Vector2(FaceU[2], FaceV), new Vector2(-11, -13), new Vector2(11, 13));
            // aviso de feixe fora da câmera (meia-lua violeta na borda)
            _warn = Img("OffscreenBeamWarning", transform, _halfMoon, new Color(Violet.r, Violet.g, Violet.b, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-70, -70), new Vector2(70, 70));
            // ampulheta partida (acima da barra cósmica de EXP no canto inferior esquerdo — sem sobreposição)
            var hgArt = ArtSprite(HourglassArt, Vector4.zero);
            _hourglassTint = hgArt != null ? Color.white : Ice;
            _hourglass = Img("Hourglass", transform, hgArt ?? MakeSprite(64, (u, v) => (Mathf.Abs(u) < Mathf.Abs(v) * 0.8f + 0.08f && Mathf.Abs(v) < 0.9f && Mathf.Abs(u + v * 0.3f) > 0.04f) ? 1f : 0f), Clear(_hourglassTint), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32, 92), new Vector2(78, 148));
            _hourglass.preserveAspect = true;
            // legendas (terço inferior, acima da barra do jogador) — Tema Global AAA Cósmico-Obsidiana + Medalhão de Perfil
            _subBg = Img("SubtitleBg", transform, _white, new Color(1f, 1f, 1f, 0f), new Vector2(0.20f, 0.21f), new Vector2(0.80f, 0.21f), new Vector2(0, -44), new Vector2(0, 44));
            _subChrome = GlobalCosmicChatTheme.ApplyToUguiBox(_subBg.rectTransform, _subBg,
                accent: Gold, frameInset: -9f, framePpuMultiplier: 3.9f, compact: true);
            _subChrome.SetAlpha(0f);
            _subPortraitChrome = GlobalCosmicChatTheme.ApplyToUguiPortrait(_subBg.transform, "SubtitlePortrait",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(66f, 66f),
                accent: Gold, photoInset: 7f);
            _subPortrait = _subPortraitChrome.Photo;
            _subPortraitChrome.SetAlpha(0f);
            _subPortraitChrome.SetVisible(false);
            _sub = Txt("Subtitle", _subBg.transform, body, 24, new Color(1f, 0.99f, 0.96f, 0f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(96, 8), new Vector2(-24, -8));
            _sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            GlobalCosmicChatTheme.StyleUguiText(_sub, colorOverride: new Color(1f, 0.99f, 0.96f, 0f));
            SetVisible(false);
        }

        public const string FrameArt = "Textures/VaelMora/UI/vael_hp_frame", DiamondArt = "Textures/VaelMora/UI/vael_hp_diamond", MedallionArt = "Textures/VaelMora/UI/vael_medallion", HourglassArt = "Textures/VaelMora/UI/vael_hourglass";
        /// <summary>Bordas da moldura (px da arte 1544×206: esq., baixo, dir., cima); a janela interna é 1048×79. Escala 1/3 → janela de 26 px.</summary>
        public static readonly Vector4 FrameBorderPx = new Vector4(248, 57, 248, 70);
        public const float FrameArtScale = 3f;
        /// <summary>Centros das 3 faces na arte do medalhão (UV).</summary>
        public static readonly float[] FaceU = { 0.39f, 0.5f, 0.61f }; public const float FaceV = 0.505f;
        static Color Clear(Color c) { c.a = 0f; return c; }

        static Sprite ArtSprite(string path, Vector4 borderPx)
        {
            var t = Resources.Load<Texture2D>(path);
            if (t == null) return null;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, borderPx);
        }
        public bool UsesArt => _faceL != null && _faceL.transform.parent.GetComponent<Image>().sprite != _disc;

        static Sprite GradientSprite()
        {
            int w = 256; var t = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++) t.SetPixel(x, 0, Color.Lerp(Crimson, Amber, x / (w - 1f)));
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, w, 1), new Vector2(0.5f, 0.5f), 100f);
        }

        public static string Spaced(string s) { var sb = new System.Text.StringBuilder(); foreach (var ch in s.ToUpperInvariant()) { sb.Append(ch); sb.Append(' '); } return sb.ToString().TrimEnd(); }

        public void SetVisible(bool v)
        {
            Visible = v;
            if (_root != null) foreach (Transform c in _root) c.gameObject.SetActive(v);
            SyncCanvasVisibility();
        }

        private void LateUpdate() => SyncCanvasVisibility();

        private void SyncCanvasVisibility()
        {
            if (_canvas == null) return;
            _canvas.enabled = Visible && !MenuOpenState.IsAnyFullMenuOpen;
        }

        public void Bind(VaelBossFight f, float dt, bool dilation, float dilationRemaining)
        {
            SyncCanvasVisibility();
            if (f == null) return;
            _hp.fillAmount = f.HpFraction;
            _ghost.fillAmount = Mathf.Max(f.Ghost.Value, f.HpFraction);
            _special.fillAmount = f.PendulumCharge / 100f;
            var face = f.PreparedFace;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            bool esp = f.Current == VaelSkill.Especial;
            _faceL.color = Glow(Gold, esp ? 0.8f : face == VaelFace.Passado ? 0.85f * pulse : 0f);
            _faceC.color = Glow(Amber, esp ? 0.8f : face == VaelFace.Presente ? 0.85f * pulse : 0f);
            _faceR.color = Glow(Violet, esp ? 0.8f : face == VaelFace.Futuro ? 0.85f * pulse : 0f);
            float va = dilation ? Mathf.Clamp01(dilationRemaining / 0.4f) * 0.55f : Mathf.MoveTowards(_vignette.color.a, 0f, dt * 2f);
            _vignette.color = new Color(0.45f, 0.35f, 1f, va);
            _hourglass.color = Glow(_hourglassTint, dilation ? 1f : 0f);
            if (_subT > 0f)
            {
                _subT -= dt;
                float a = Mathf.Clamp01(_subT / 0.3f) * Mathf.Clamp01((VaelLines.SubtitleSeconds - _subT) / 0.15f + 0.01f);
                _sub.color = new Color(GlobalCosmicChatTheme.BodyWhiteText.r, GlobalCosmicChatTheme.BodyWhiteText.g, GlobalCosmicChatTheme.BodyWhiteText.b, a);
                _subChrome?.SetAlpha(a);
                _subChrome?.TickPulse(Time.unscaledTime, a);
                bool showPortrait = _subPortrait != null && _subPortrait.texture != null && a > 0.004f;
                _subPortraitChrome?.SetVisible(showPortrait);
                if (showPortrait) _subPortraitChrome?.SetAlpha(a);
            }
            else if (_sub.color.a > 0f)
            {
                _sub.color = new Color(1f, 0.99f, 0.96f, 0f);
                _subChrome?.SetAlpha(0f);
                _subPortraitChrome?.SetVisible(false);
            }
            if (_warnT > 0f) { _warnT -= dt; var c = _warn.color; c.a = Mathf.Clamp01(_warnT / 0.25f) * (0.7f + 0.3f * Mathf.Sin(Time.time * 18f)); _warn.color = c; }
        }

        static Color Glow(Color c, float a) { c.a = a; return c; }
        public float FaceGlow(VaelFace face) => face == VaelFace.Passado ? _faceL.color.a : face == VaelFace.Presente ? _faceC.color.a : _faceR.color.a;

        public void Subtitle(string speaker, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastSubtitle = text;
            _sub.supportRichText = true;
            _sub.text = $"<color=#FFD96A><b>{speaker}:</b></color>  {text}";
            _subT = VaelLines.SubtitleSeconds;
            if (_subPortrait != null)
            {
                Texture2D tex = CharacterPortraitView.LoadForDialogueSpeaker("vael", speaker, fallbackToHero: false);
                CharacterPortraitView.ApplyUnstretched(_subPortrait, tex);
                _subPortraitChrome?.SetVisible(tex != null);
            }
        }

        /// <summary>Meia-lua violeta na borda da tela, na direção do feixe que nasce fora da câmera (1,2 s antes).</summary>
        public void OffscreenWarning(Camera cam, Vector3 worldPos, float seconds)
        {
            if (cam == null) return;
            var vp = cam.WorldToViewportPoint(worldPos);
            bool on = vp.z > 0f && vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.98f;
            if (on) return;
            var d = new Vector2(vp.x - 0.5f, vp.y - 0.5f); if (vp.z < 0f) d = -d; if (d.sqrMagnitude < 1e-4f) d = Vector2.down;
            d.Normalize();
            var rt = (RectTransform)_warn.transform; var size = ((RectTransform)transform).rect.size;
            float k = Mathf.Min((size.x * 0.5f - 70f) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), (size.y * 0.5f - 70f) / Mathf.Max(1e-3f, Mathf.Abs(d.y)));
            rt.anchoredPosition = d * k; rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            _warnT = seconds;
        }
    }
}
