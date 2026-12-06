using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD da Árvore Ancestral (GUARDIANS_DESIGN §1): barra de HP única no topo — moldura de madeira escura com filetes de vidro,
    /// preenchimento esmeralda → ouro, losangos de fase em 60% e 25% — e, à esquerda, o contador de soldados da floresta;
    /// contorno esmeralda na barra enquanto a defesa extra (−25%) estiver ativa. Sem barra de postura (o design não tem).
    /// </summary>
    public sealed class AncestralTreeHud : MonoBehaviour
    {
        public const float BarWidth = 900f, BarHeight = 46f;
        public const string FrameTexture = "Textures/UI/Tree/tree_hp_frame", SoldierIconTexture = "Textures/UI/Tree/tree_soldier_icon";
        public bool HasMaykeFrame { get; private set; }
        public bool HasMaykeIcon { get; private set; }
        public static readonly float[] PhaseMarks = { 0.60f, 0.25f };
        public static readonly Color Emerald = new Color(0.16f, 0.85f, 0.45f), Gold = new Color(1f, 0.78f, 0.25f), Wood = new Color(0.20f, 0.12f, 0.07f, 0.96f);

        private Image _fill, _defense, _soldierIcon;
        private Text _title, _soldiers;
        private GameObject _root;
        public float Hp01 { get; private set; } = 1f;
        public int SoldierCount { get; private set; }
        public bool DefenseOutline => _defense != null && _defense.enabled;
        public bool Visible => _root != null && _root.activeSelf;

        public static AncestralTreeHud Create(Camera cam)
        {
            var go = new GameObject("AncestralTree_HUD");
            var h = go.AddComponent<AncestralTreeHud>();
            h.Build(cam);
            return h;
        }

        private void Build(Camera cam)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = cam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = cam; canvas.planeDistance = 0.45f; canvas.sortingOrder = 55;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _root = new GameObject("TreeBossBar", typeof(RectTransform));
            var rt = (RectTransform)_root.transform; rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, -110f); rt.sizeDelta = new Vector2(BarWidth, BarHeight);

            _defense = Img("DefenseOutline", rt, new Color(Emerald.r, Emerald.g, Emerald.b, 0.9f), Vector2.zero, new Vector2(BarWidth + 16f, BarHeight + 16f));
            _defense.enabled = false;
            Img("WoodFrame", rt, Wood, Vector2.zero, new Vector2(BarWidth + 8f, BarHeight + 8f));
            Img("Back", rt, new Color(0.03f, 0.05f, 0.04f, 0.9f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _fill = Img("Fill", rt, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            _fill.sprite = GradientSprite(); _fill.type = Image.Type.Filled; _fill.fillMethod = Image.FillMethod.Horizontal; _fill.fillOrigin = 0; _fill.fillAmount = 1f;
            // moldura do Mayke (ui/tree): janela interna = 883×49 de 1188×504 → escala para a barra de 900 px
            var frameTex = Resources.Load<Texture2D>(FrameTexture);
            if (frameTex != null)
            {
                float k = BarWidth / 883f;
                var fi = Img("MaykeFrame", rt, Color.white, Vector2.zero, new Vector2(1188f * k, 504f * k));
                fi.sprite = Sprite.Create(frameTex, new Rect(0, 0, frameTex.width, frameTex.height), new Vector2(0.5f, 0.5f));
                HasMaykeFrame = true;
            }
            // filetes de vidro translúcido
            if (!HasMaykeFrame) Img("GlassTop", rt, new Color(0.85f, 1f, 0.95f, 0.35f), new Vector2(0f, BarHeight * 0.5f - 2f), new Vector2(BarWidth, 2f));
            if (!HasMaykeFrame) Img("GlassBottom", rt, new Color(0.85f, 1f, 0.95f, 0.2f), new Vector2(0f, -BarHeight * 0.5f + 2f), new Vector2(BarWidth, 1.5f));
            foreach (var m in PhaseMarks)
            {
                var d = Img("PhaseMark_" + Mathf.RoundToInt(m * 100), rt, Gold, new Vector2((m - 0.5f) * BarWidth, 0f), new Vector2(13f, 13f));
                d.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            _title = Txt("Title", rt, font, 24, new Vector2(0f, BarHeight * 0.5f + 62f), new Vector2(BarWidth, 30f), TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            var iconTex = Resources.Load<Texture2D>(SoldierIconTexture);
            if (iconTex != null)
            {
                _soldierIcon = Img("SoldierIcon", rt, Color.white, new Vector2(-BarWidth * 0.5f - 150f, 0f), new Vector2(64f, 64f));
                _soldierIcon.sprite = Sprite.Create(iconTex, new Rect(0, 0, iconTex.width, iconTex.height), new Vector2(0.5f, 0.5f));
                HasMaykeIcon = true;
            }
            else
            {
                _soldierIcon = Img("SoldierIcon", rt, Emerald, new Vector2(-BarWidth * 0.5f - 52f, 0f), new Vector2(18f, 18f));
                _soldierIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            _soldiers = Txt("SoldierCount", rt, font, 22, new Vector2(-BarWidth * 0.5f - (HasMaykeIcon ? 96f : 24f), 0f), new Vector2(44f, 28f), TextAnchor.MiddleLeft);
            Show(false);
        }

        public void Show(bool on) { if (_root != null) _root.SetActive(on); }

        public void Set(float hp01, int soldiers, bool defenseActive, string title)
        {
            Hp01 = Mathf.Clamp01(hp01); SoldierCount = Mathf.Max(0, soldiers);
            _fill.fillAmount = Hp01;
            _defense.enabled = defenseActive;
            _soldiers.text = "×" + SoldierCount;
            var c = SoldierCount > 0 ? Emerald : new Color(Emerald.r, Emerald.g, Emerald.b, 0.3f);
            _soldierIcon.color = HasMaykeIcon ? new Color(1f, 1f, 1f, SoldierCount > 0 ? 1f : 0.35f) : c; _soldiers.color = c;
            if (title != null) _title.text = title;
        }

        private static Sprite GradientSprite()
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "tree_hp_gradient" };
            for (int x = 0; x < 64; x++) t.SetPixel(x, 0, Color.Lerp(Emerald, Gold, x / 63f));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
        }

        private static Image Img(string n, RectTransform p, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = size;
            var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        private static Text Txt(string n, RectTransform p, Font f, int size, Vector2 pos, Vector2 box, TextAnchor a)
        {
            var go = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)go.transform; r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = pos; r.sizeDelta = box;
            var t = go.AddComponent<Text>(); t.font = f; t.fontSize = size; t.alignment = a; t.color = new Color(0.95f, 0.92f, 0.8f); t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; return t;
        }
    }
}
