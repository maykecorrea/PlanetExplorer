using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD do Rei Glob (GUARDIANS_DESIGN §3): barra no topo central seguro com moldura de ferro de nave corroído
    /// (proporção real casada com o vão hexagonal 723×77 de glob_hp_frame, sem cortar no topo nem sobrar buraco);
    /// na forma 12x a moldura racha (glob_hp_frame_12x), o preenchimento vira violeta-carmesim e o título muda.
    /// </summary>
    public sealed class GlobKingHud : MonoBehaviour
    {
        // glob_hp_frame.png (1188×504): vão principal da barra y=[213..289] (H=77), x=[234..956] (W=723), arte visível 1101×273
        public const float BarWidth = 312f, BarHeight = 33f;
        public const string Folder = "Textures/UI/Glob/";
        public const float FrameSrcW = 1188f, FrameSrcH = 504f, WindowX0 = 234f, WindowX1 = 957f;
        public static readonly Color Green = new Color(0.35f, 1f, 0.55f), Violet = new Color(0.6f, 0.35f, 1f), Crimson = new Color(0.9f, 0.12f, 0.35f);

        private Canvas _canvas;
        private Image _fill, _ghost, _frame, _arrowL, _arrowR, _dashEdge; private Text _title; private GameObject _root;
        private Sprite _frame1, _frame12, _grad1, _grad12;
        public bool HasMaykeFrames => _frame1 != null && _frame12 != null;
        public bool Form12x { get; private set; }
        public float Hp01 { get; private set; } = 1f;
        public string Title => _title != null ? _title.text : null;
        public bool ArrowsOn => _arrowL != null && _arrowL.enabled;
        public bool DashEdgeOn => _dashEdge != null && _dashEdge.enabled;
        public float DashEdgeSide { get; private set; }
        public bool Visible => _root != null && _root.activeSelf;

        public static GlobKingHud Create(Camera cam) { var go = new GameObject("GlobKing_HUD"); var h = go.AddComponent<GlobKingHud>(); h.Build(cam); return h; }

        private void Build(Camera cam)
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = null;
            _canvas.sortingOrder = 105;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;

            _root = new GameObject("GlobBossBar", typeof(RectTransform));
            var rt = (RectTransform)_root.transform; rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            // Centralizado em y = -90 px: arte visível (H ≈ 118 px) ocupa y = -31..-149 px (nunca corta no topo da tela!)
            rt.anchoredPosition = new Vector2(0f, -90f);
            rt.sizeDelta = new Vector2(BarWidth, BarHeight);

            // Cavidade hexagonal mascarada (tip = 32/723 = 0.044) casada ao pixel com a abertura 723×77 da moldura
            var cavity = VaelMoraBossHudLayout.CreateMaskedCavity(rt, new Vector2(BarWidth, BarHeight), 0.044f);
            Img("Back", cavity, new Color(0.02f, 0.05f, 0.06f, 0.94f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost = Img("GhostFill", cavity, new Color(0.95f, 0.96f, 1f, 0.78f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost.sprite = SolidSprite(); _ghost.type = Image.Type.Filled; _ghost.fillMethod = Image.FillMethod.Horizontal; _ghost.fillOrigin = 0; _ghost.fillAmount = 1f;
            _grad1 = Grad(Green, Violet); _grad12 = Grad(Violet, Crimson);
            _fill = Img("Fill", cavity, new Color(1f, 1f, 1f, 0.96f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _fill.sprite = _grad1; _fill.type = Image.Type.Filled; _fill.fillMethod = Image.FillMethod.Horizontal; _fill.fillOrigin = 0; _fill.fillAmount = 1f;
            var sheen = Img("GlassSheen", cavity, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            sheen.sprite = VaelMoraBossHudLayout.GetGlassSheenSprite();

            _frame1 = Load("glob_hp_frame"); _frame12 = Load("glob_hp_frame_12x");
            float k = BarWidth / (WindowX1 - WindowX0);
            _frame = Img("MaykeFrame", rt, Color.white, new Vector2(-1f * k, -1f * k), new Vector2(FrameSrcW * k, FrameSrcH * k));
            _frame.sprite = _frame1; _frame.enabled = _frame1 != null;

            // Título nítido posicionado ACIMA da moldura (y = -20 px do topo), nunca enterrado dentro do ferro!
            _title = Txt("Title", rt, new Vector2(0f, 70f));
            VaelMoraBossHudLayout.StyleBossTitle(_title, Green);

            var at = Load("glob_current_arrows");
            _arrowL = Arrow("CurrentArrows_L", at, 0f); _arrowR = Arrow("CurrentArrows_R", at, 1f);
            _dashEdge = Arrow("TitanDashEdge", at, 1f); _dashEdge.rectTransform.sizeDelta = new Vector2(260f, 360f);
            Show(false);
        }

        private Sprite Load(string n) { var t = Resources.Load<Texture2D>(Folder + n); return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)) : null; }

        private Image Arrow(string n, Sprite s, float ax)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(transform, false);
            r.anchorMin = r.anchorMax = new Vector2(ax, 0.5f); r.pivot = new Vector2(ax, 0.5f); r.sizeDelta = new Vector2(200f, 200f);
            var i = go.AddComponent<Image>(); i.sprite = s; i.raycastTarget = false; i.color = s != null ? Color.white : new Color(0.4f, 1f, 1f, 0.6f); i.enabled = false; return i;
        }

        public void Show(bool on) { if (_root != null) _root.SetActive(on); if (!on) { Arrows(false, 1f); DashEdge(false, 1f); } SyncCanvasVisibility(); }

        private void LateUpdate() => SyncCanvasVisibility();

        private void SyncCanvasVisibility()
        {
            if (_canvas == null) return;
            _canvas.enabled = Visible && !MenuOpenState.IsAnyFullMenuOpen;
        }

        /// <param name="dirX">+1 = correnteza puxa para a direita (arte aponta para a esquerda → espelha).</param>
        public void Arrows(bool on, float dirX)
        {
            foreach (var a in new[] { _arrowL, _arrowR })
            {
                if (a == null) continue;
                a.enabled = on; a.rectTransform.localScale = new Vector3(dirX > 0f ? -1f : 1f, 1f, 1f);
                if (on) a.color = new Color(1f, 1f, 1f, 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 9f));
            }
        }

        /// <summary>Titã 12x fora do quadro: setas carmesim pulsando na borda de onde a Arrancada vem (side +1 = direita), apontando para dentro.</summary>
        public void DashEdge(bool on, float side)
        {
            if (_dashEdge == null) return;
            _dashEdge.enabled = on; DashEdgeSide = side; if (!on) return;
            var r = _dashEdge.rectTransform; float ax = side > 0f ? 1f : 0f;
            r.anchorMin = r.anchorMax = new Vector2(ax, 0.32f); r.pivot = new Vector2(ax, 0.5f); r.anchoredPosition = Vector2.zero;
            r.localScale = new Vector3(side > 0f ? 1f : -1f, 1f, 1f);
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            _dashEdge.color = new Color(1f, 0.25f + 0.2f * k, 0.4f, 0.7f + 0.3f * k);
        }

        public void Set(float hp01, bool form12x, string title)
        {
            SyncCanvasVisibility();
            Hp01 = Mathf.Clamp01(hp01); _fill.fillAmount = Hp01;
            if (_ghost != null)
            {
                float dt = Time.deltaTime > 0f ? Time.deltaTime : 0.016f;
                _ghost.fillAmount = _ghost.fillAmount > Hp01
                    ? Mathf.MoveTowards(_ghost.fillAmount, Hp01, dt * 0.35f)
                    : Hp01;
            }
            if (form12x != Form12x || _fill.sprite == null)
            {
                Form12x = form12x; _fill.sprite = form12x ? _grad12 : _grad1;
                var fr = form12x ? _frame12 : _frame1; _frame.sprite = fr; _frame.enabled = fr != null;
            }
            if (title != null) { _title.text = title; _title.color = form12x ? new Color(1f, 0.62f, 0.78f) : new Color(0.78f, 1f, 0.92f); }
        }

        private static Sprite SolidSprite()
        {
            var t = Texture2D.whiteTexture;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite Grad(Color a, Color b)
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) t.SetPixel(x, 0, Color.Lerp(a, b, x / 63f));
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
        }

        private static Image Img(string n, RectTransform p, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
            var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        private static Text Txt(string n, RectTransform p, Vector2 pos)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = new Vector2(BarWidth + 220f, 32f);
            var t = go.AddComponent<Text>();
            t.font = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 20; t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; return t;
        }
    }
}
