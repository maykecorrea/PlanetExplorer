using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD da Serpente Cósmica (GUARDIANS_DESIGN §2): barra única de HP no topo central seguro (moldura de mármore
    /// prateado casada ao pixel com cavidade pontiaguda mascarada), 3 ícones de cabeça centralizados logo abaixo da barra
    /// (zero colisão com o cartão do herói à esquerda) e meias-luas nas bordas da tela para botes laterais fora da câmera.
    /// </summary>
    public sealed class CosmicSerpentHud : MonoBehaviour
    {
        // serp_hp_frame.png (1188×504): janela interna y=[239..265] (H=27), x=[104..1083] (W=980), arte visível 1134×91
        public const float BarWidth = 496f, BarHeight = 15f;
        public const string Folder = "Textures/UI/Serpent/";
        public static readonly string[] IconNames = { "serp_icon_esquerda_veneno", "serp_icon_meio_ozonio", "serp_icon_direita_bote" };
        public static readonly float[] PhaseMarks = { CosmicSerpentFight.SpecialHp1, CosmicSerpentFight.SpecialHp2 };
        public static readonly Color[] HeadTint = { new Color(0.7f, 0.4f, 1f), new Color(0.92f, 0.96f, 1f), new Color(0.3f, 1f, 0.5f) };
        static readonly Color Silver = new Color(0.82f, 0.86f, 0.9f), Emerald = new Color(0.2f, 0.9f, 0.55f);

        private Canvas _canvas;
        private Image _fill, _ghost; private Text _title; private GameObject _root;
        private readonly Image[] _icons = new Image[3];
        private Image _edgeL, _edgeR;
        public bool HasMaykeFrame { get; private set; }
        public int MaykeIcons { get; private set; }
        public float Hp01 { get; private set; } = 1f;
        public int LitHead { get; private set; } = -1;
        public bool EdgeLeft => _edgeL != null && _edgeL.enabled;
        public bool EdgeRight => _edgeR != null && _edgeR.enabled;
        public bool Visible => _root != null && _root.activeSelf;

        public static CosmicSerpentHud Create(Camera cam) { var go = new GameObject("CosmicSerpent_HUD"); var h = go.AddComponent<CosmicSerpentHud>(); h.Build(cam); return h; }

        private void Build(Camera cam)
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = null;
            _canvas.sortingOrder = 105;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var font = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _root = new GameObject("SerpentBossBar", typeof(RectTransform));
            var rt = (RectTransform)_root.transform; rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -62f);
            rt.sizeDelta = new Vector2(BarWidth, BarHeight);

            // Cavidade mascarada pontiaguda (<=====>) casada exatamente com o vão de 27px do mármore
            var cavity = VaelMoraBossHudLayout.CreateMaskedCavity(rt, new Vector2(BarWidth, BarHeight), 0.012f);
            Img("Back", cavity, new Color(0.03f, 0.04f, 0.07f, 0.94f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost = Img("GhostFill", cavity, new Color(0.92f, 0.95f, 1f, 0.78f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost.sprite = SolidSprite(); _ghost.type = Image.Type.Filled; _ghost.fillMethod = Image.FillMethod.Horizontal; _ghost.fillOrigin = 0; _ghost.fillAmount = 1f;
            _fill = Img("Fill", cavity, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            _fill.sprite = Gradient(); _fill.type = Image.Type.Filled; _fill.fillMethod = Image.FillMethod.Horizontal; _fill.fillOrigin = 0; _fill.fillAmount = 1f;
            var sheen = Img("GlassSheen", cavity, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            sheen.sprite = VaelMoraBossHudLayout.GetGlassSheenSprite();

            var ft = Resources.Load<Texture2D>(Folder + "serp_hp_frame");
            if (ft != null)
            {
                float k = BarWidth / 980f;
                var fi = Img("MaykeFrame", rt, Color.white, new Vector2(0.5f * k, 0f), new Vector2(1188f * k, 504f * k));
                fi.sprite = Sprite.Create(ft, new Rect(0, 0, ft.width, ft.height), new Vector2(0.5f, 0.5f));
                HasMaykeFrame = true;
            }
            else
            {
                Img("SilverFrame", rt, Silver, Vector2.zero, new Vector2(BarWidth + 8f, BarHeight + 8f)).transform.SetAsFirstSibling();
                foreach (var m in PhaseMarks) Img("PhaseMark_" + Mathf.RoundToInt(m * 100), rt, Silver, new Vector2((m - 0.5f) * BarWidth, 0f), new Vector2(8f, 8f)).rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }

            _title = Txt("Title", rt, font, 20, new Vector2(0f, 34f), new Vector2(BarWidth + 100f, 28f));
            VaelMoraBossHudLayout.StyleBossTitle(_title, Emerald);

            // 3 ícones das cabeças centralizados logo abaixo da barra (nunca sobrepõem o cartão do herói/party!)
            for (int i = 0; i < 3; i++)
            {
                var t = Resources.Load<Texture2D>(Folder + IconNames[i]);
                _icons[i] = Img("HeadIcon_" + i, rt, t != null ? Color.white : HeadTint[i], new Vector2((i - 1) * 48f, -40f), new Vector2(38f, 38f));
                if (t != null) { _icons[i].sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)); MaykeIcons++; }
            }

            var et = Resources.Load<Texture2D>(Folder + "serp_edge_warning");
            _edgeL = Edge("EdgeWarn_L", et, 0f, 1f); _edgeR = Edge("EdgeWarn_R", et, 1f, -1f);
            Show(false);
        }

        private Image Edge(string n, Texture2D t, float ax, float flip)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(transform, false);
            r.anchorMin = r.anchorMax = new Vector2(ax, 0.5f); r.pivot = new Vector2(ax, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(160f, 160f);
            r.localScale = new Vector3(flip, 1f, 1f);
            var i = go.AddComponent<Image>(); i.raycastTarget = false; i.color = t != null ? Color.white : new Color(0.3f, 1f, 0.5f, 0.6f);
            if (t != null) i.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            i.enabled = false; return i;
        }

        public void Show(bool on) { if (_root != null) _root.SetActive(on); if (!on) Edges(false, false); SyncCanvasVisibility(); }
        public void Edges(bool left, bool right) { if (_edgeL != null) _edgeL.enabled = left; if (_edgeR != null) _edgeR.enabled = right; }

        private void LateUpdate() => SyncCanvasVisibility();

        private void SyncCanvasVisibility()
        {
            if (_canvas == null) return;
            _canvas.enabled = Visible && !MenuOpenState.IsAnyFullMenuOpen;
        }

        /// <param name="litHead">cabeça avisando/atacando (−1 nenhuma); pulsa em escala e brilho.</param>
        public void Set(float hp01, int litHead, string title)
        {
            SyncCanvasVisibility();
            Hp01 = Mathf.Clamp01(hp01); LitHead = litHead; _fill.fillAmount = Hp01;
            if (_ghost != null)
            {
                float dt = Time.deltaTime > 0f ? Time.deltaTime : 0.016f;
                _ghost.fillAmount = _ghost.fillAmount > Hp01
                    ? Mathf.MoveTowards(_ghost.fillAmount, Hp01, dt * 0.35f)
                    : Hp01;
            }
            float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 14f);
            for (int i = 0; i < 3; i++)
            {
                bool lit = i == litHead;
                _icons[i].rectTransform.localScale = Vector3.one * (lit ? 1.18f * pulse : 0.88f);
                var baseC = MaykeIcons > 0 ? Color.white : HeadTint[i];
                _icons[i].color = new Color(baseC.r, baseC.g, baseC.b, lit ? 1f : 0.35f);
            }
            if (title != null) _title.text = title;
        }

        private static Sprite SolidSprite()
        {
            var t = Texture2D.whiteTexture;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite Gradient()
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "serp_hp_gradient" };
            for (int x = 0; x < 64; x++) t.SetPixel(x, 0, Color.Lerp(new Color(0.45f, 0.3f, 0.8f), Emerald, x / 63f));
            t.Apply(); return Sprite.Create(t, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
        }

        private static Image Img(string n, RectTransform p, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
            var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        private static Text Txt(string n, RectTransform p, Font f, int size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = box;
            var t = go.AddComponent<Text>(); t.font = f; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.92f, 0.95f, 1f); t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; return t;
        }
    }
}
