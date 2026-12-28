using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// HUD da Árvore Ancestral (GUARDIANS_DESIGN §1): barra de HP única no topo central seguro — moldura de madeira
    /// e vinhas com cavidade pontiaguda mascarada ao pixel, preenchimento esmeralda → ouro com rastro fantasma e brilho
    /// de vidro, losangos de fase em 60% e 25%, e contador de soldados à esquerda sem colidir com o cartão da party.
    /// </summary>
    public sealed class AncestralTreeHud : MonoBehaviour
    {
        // tree_hp_frame.png (1188×504): janela interna y=[228..275] (H=48), x=[153..1034] (W=882), arte visível 1142×99
        // Proporção equilibrada de boss (imponente sem dominar a tela): moldura visível ~570×49 px, folga ampla para Party e Minimapa
        public const float BarWidth = 440f, BarHeight = 24f;
        public const string FrameTexture = "Textures/UI/Tree/tree_hp_frame", SoldierIconTexture = "Textures/UI/Tree/tree_soldier_icon";
        public bool HasMaykeFrame { get; private set; }
        public bool HasMaykeIcon { get; private set; }
        public static readonly float[] PhaseMarks = { 0.60f, 0.25f };
        public static readonly Color Emerald = new Color(0.16f, 0.85f, 0.45f), Gold = new Color(1f, 0.78f, 0.25f), Wood = new Color(0.20f, 0.12f, 0.07f, 0.96f);

        private Canvas _canvas;
        private Image _fill, _ghost, _defense, _soldierIcon;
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
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = null;
            _canvas.sortingOrder = 105;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;
            var font = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var bodyFont = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;

            _root = new GameObject("TreeBossBar", typeof(RectTransform));
            var rt = (RectTransform)_root.transform; rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -64f);
            rt.sizeDelta = new Vector2(BarWidth, BarHeight);

            // Brilho esmeralda de defesa ativa (-25%) casado com o contorno pontiagudo da barra
            _defense = Img("DefenseOutline", rt, new Color(Emerald.r, Emerald.g, Emerald.b, 0.88f), Vector2.zero, new Vector2(BarWidth + 12f, BarHeight + 10f));
            _defense.sprite = VaelMoraBossHudLayout.GetChevronMaskSprite(0.019f);
            _defense.enabled = false;

            var frameTex = Resources.Load<Texture2D>(FrameTexture);
            if (frameTex == null)
                Img("WoodFrame", rt, Wood, Vector2.zero, new Vector2(BarWidth + 8f, BarHeight + 8f));

            // Cavidade mascarada pontiaguda (<=====>): zero cantos retangulares vazando atrás da moldura de vinhas!
            var cavity = VaelMoraBossHudLayout.CreateMaskedCavity(rt, new Vector2(BarWidth, BarHeight), 0.018f);
            Img("Back", cavity, new Color(0.03f, 0.06f, 0.04f, 0.94f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost = Img("GhostFill", cavity, new Color(1f, 0.95f, 0.72f, 0.78f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            _ghost.sprite = SolidSprite(); _ghost.type = Image.Type.Filled; _ghost.fillMethod = Image.FillMethod.Horizontal; _ghost.fillOrigin = 0; _ghost.fillAmount = 1f;
            _fill = Img("Fill", cavity, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            _fill.sprite = GradientSprite(); _fill.type = Image.Type.Filled; _fill.fillMethod = Image.FillMethod.Horizontal; _fill.fillOrigin = 0; _fill.fillAmount = 1f;
            var sheen = Img("GlassSheen", cavity, Color.white, Vector2.zero, new Vector2(BarWidth, BarHeight));
            sheen.sprite = VaelMoraBossHudLayout.GetGlassSheenSprite();

            if (frameTex != null)
            {
                float k = BarWidth / 882f;
                // offsetFromImgCenterY = -1 px (em 504 px): deslocamento fino de +1*k no espaço UI para centralizar na cavidade
                var fi = Img("MaykeFrame", rt, Color.white, new Vector2(0.5f * k, -1f * k), new Vector2(1188f * k, 504f * k));
                fi.sprite = Sprite.Create(frameTex, new Rect(0, 0, frameTex.width, frameTex.height), new Vector2(0.5f, 0.5f));
                HasMaykeFrame = true;
            }
            else
            {
                Img("GlassTop", rt, new Color(0.85f, 1f, 0.95f, 0.35f), new Vector2(0f, BarHeight * 0.5f - 1.5f), new Vector2(BarWidth, 2f));
                Img("GlassBottom", rt, new Color(0.85f, 1f, 0.95f, 0.2f), new Vector2(0f, -BarHeight * 0.5f + 1.5f), new Vector2(BarWidth, 1.5f));
            }

            foreach (var m in PhaseMarks)
            {
                var d = Img("PhaseMark_" + Mathf.RoundToInt(m * 100), rt, Gold, new Vector2((m - 0.5f) * BarWidth, 0f), new Vector2(8f, 8f));
                d.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            // Título centralizado logo acima da moldura (sem colidir com Party ou Minimapa)
            _title = Txt("Title", rt, font, 20, new Vector2(0f, 36f), new Vector2(BarWidth + 120f, 28f), TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            _title.color = new Color(0.96f, 0.94f, 0.82f);
            VaelMoraBossHudLayout.StyleBossTitle(_title, Emerald);

            // Emblema + contador de soldados centralizados logo abaixo da moldura (zero colisão com o cartão do herói/party em qualquer aspect ratio!)
            var iconTex = Resources.Load<Texture2D>(SoldierIconTexture);
            if (iconTex != null)
            {
                _soldierIcon = Img("SoldierIcon", rt, Color.white, new Vector2(-18f, -42f), new Vector2(36f, 36f));
                _soldierIcon.sprite = Sprite.Create(iconTex, new Rect(0, 0, iconTex.width, iconTex.height), new Vector2(0.5f, 0.5f));
                HasMaykeIcon = true;
            }
            else
            {
                _soldierIcon = Img("SoldierIcon", rt, Emerald, new Vector2(-14f, -42f), new Vector2(14f, 14f));
                _soldierIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            _soldiers = Txt("SoldierCount", rt, bodyFont, 18, new Vector2(HasMaykeIcon ? 24f : 18f, -42f), new Vector2(44f, 24f), TextAnchor.MiddleLeft);
            _soldiers.fontStyle = FontStyle.Bold;
            VaelMoraBossHudLayout.StyleBossTitle(_soldiers, Emerald);

            Show(false);
        }

        public void Show(bool on)
        {
            if (_root != null) _root.SetActive(on);
            SyncCanvasVisibility();
        }

        private void LateUpdate() => SyncCanvasVisibility();

        private void SyncCanvasVisibility()
        {
            if (_canvas == null) return;
            _canvas.enabled = Visible && !MenuOpenState.IsAnyFullMenuOpen;
        }

        public void Set(float hp01, int soldiers, bool defenseActive, string title)
        {
            SyncCanvasVisibility();
            Hp01 = Mathf.Clamp01(hp01);
            SoldierCount = Mathf.Max(0, soldiers);
            _fill.fillAmount = Hp01;
            if (_ghost != null)
            {
                float dt = Time.deltaTime > 0f ? Time.deltaTime : 0.016f;
                _ghost.fillAmount = _ghost.fillAmount > Hp01
                    ? Mathf.MoveTowards(_ghost.fillAmount, Hp01, dt * 0.35f)
                    : Hp01;
            }
            _defense.enabled = defenseActive;
            _soldiers.text = "×" + SoldierCount;
            var c = SoldierCount > 0 ? Emerald : new Color(Emerald.r, Emerald.g, Emerald.b, 0.35f);
            _soldierIcon.color = HasMaykeIcon ? new Color(1f, 1f, 1f, SoldierCount > 0 ? 1f : 0.35f) : c;
            _soldiers.color = c;
            if (title != null) _title.text = title;
        }

        private static Sprite SolidSprite()
        {
            var t = Texture2D.whiteTexture;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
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
