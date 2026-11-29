using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    public enum LiquidVitalKind
    {
        Health,
        Mana
    }

    /// <summary>
    /// Barra de HP/MP com a moldura oficial (tubo de vidro, tampas douradas, 9-slice) e
    /// preenchimento de "poeira líquida cósmica" no shader (nebulosa rolando, cristais flutuando,
    /// menisco ondulando, rastro atrasado, flash, pulso).
    /// As bordas do 9-slice escalam com a altura da barra (antes ficavam em 98 px nativos numa barra de ~33 px,
    /// as tampas não batiam com a cavidade e o líquido "estourava" por cima delas). O líquido é recortado
    /// por RectMask2D exatamente na cavidade de vidro.
    /// Ligada a <see cref="DelayedVitalBarModel"/> — lê os mesmos HP/MP do HUD, sem inventar stats.
    /// </summary>
    public sealed class LiquidVitalBarView : MonoBehaviour
    {
        public const string FrameResource = "Textures/UI/hud_header/hud_vital_bar_frame";
        public const string MaterialResource = "UI/LiquidVitalBar";
        public const string ShaderName = "UI/LiquidVitalBar";

        // Arte recortada (915×121, 2 px de folga). Bordas do 9-slice protegem as tampas.
        public const float NativeWidth = 915f;
        public const float NativeHeight = 121f;
        public const float Aspect = NativeWidth / NativeHeight;
        public const float BorderLeft = 98f;
        public const float BorderRight = 97f;
        public const float BorderTop = 12f;
        public const float BorderBottom = 12f;
        // Cavidade interna (entre tampas e filetes ciano) em pixels nativos.
        public const float InsetLeft = 86f;
        public const float InsetRight = 86f;
        public const float InsetTop = 24f;
        public const float InsetBottom = 22f;
        /// <summary>Folga mínima (px) entre as barras de HP e MP, para as tampas douradas não se sobreporem.</summary>
        public const float BarGapPx = 6f;

        // Rubi (HP) e safira (MP); o brilho da safira segue PDDesignSystem.SapphireBorder/CyanAccent.
        public static readonly Color HpLiquid = new Color(0.72f, 0.04f, 0.12f, 1f);
        public static readonly Color HpDeep = new Color(0.26f, 0.01f, 0.05f, 1f);
        public static readonly Color HpHi = new Color(1.00f, 0.40f, 0.44f, 1f);
        public static readonly Color HpGhost = new Color(0.42f, 0.05f, 0.10f, 0.62f);
        public static readonly Color MpLiquid = new Color(0.10f, 0.42f, 0.88f, 1f);
        public static readonly Color MpDeep = new Color(0.02f, 0.08f, 0.27f, 1f);
        public static readonly Color MpHi = new Color(0.45f, 0.84f, 1.00f, 1f);
        public static readonly Color MpGhost = new Color(0.05f, 0.10f, 0.28f, 0.62f);
        public static readonly Color HealColor = new Color(0.62f, 1.00f, 0.74f, 0.80f);

        public RectTransform Root { get; private set; }
        public Text ValueText { get; private set; }
        public Material LiquidMaterial { get; private set; }
        public LiquidVitalKind Kind { get; private set; }

        private Image _liquidImage;
        private Image _frameImage;
        private Vector2 _basePos;
        private static Sprite _runtimeSprite;
        private static readonly int IdFill = Shader.PropertyToID("_Fill");
        private static readonly int IdGhostFill = Shader.PropertyToID("_GhostFill");
        private static readonly int IdLiquidColor = Shader.PropertyToID("_LiquidColor");
        private static readonly int IdLiquidDeep = Shader.PropertyToID("_LiquidDeep");
        private static readonly int IdLiquidHi = Shader.PropertyToID("_LiquidHi");
        private static readonly int IdGhostColor = Shader.PropertyToID("_GhostColor");
        private static readonly int IdHealColor = Shader.PropertyToID("_HealColor");
        private static readonly int IdSlosh = Shader.PropertyToID("_Slosh");
        private static readonly int IdSloshPhase = Shader.PropertyToID("_SloshPhase");
        private static readonly int IdFlash = Shader.PropertyToID("_Flash");
        private static readonly int IdHealShimmer = Shader.PropertyToID("_HealShimmer");
        private static readonly int IdHealPreview = Shader.PropertyToID("_HealPreview");
        private static readonly int IdLowPulse = Shader.PropertyToID("_LowPulse");
        private static readonly int IdAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int IdCheap = Shader.PropertyToID("_Cheap");
        private static readonly int IdRectAspect = Shader.PropertyToID("_RectAspect");

        public static Vector2 SizeForWidth(float width)
        {
            return new Vector2(width, width / Aspect);
        }

        public static LiquidVitalBarView Build(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            LiquidVitalKind kind, Font font, int fontSize = 11)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var view = go.AddComponent<LiquidVitalBarView>();
            view.Root = rt;
            view.Kind = kind;
            view._basePos = anchoredPos;
            view.BuildVisuals(font, fontSize);
            return view;
        }

        private void BuildVisuals(Font font, int fontSize)
        {
            var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(transform, false);
            var frameRt = (RectTransform)frameGo.transform;
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            var frameImg = frameGo.GetComponent<Image>();
            frameImg.raycastTarget = false;
            _frameImage = frameImg;
            Sprite frameSprite = LoadFrameSprite();
            if (frameSprite != null)
            {
                frameImg.sprite = frameSprite;
                frameImg.type = Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = FrameBorderMultiplier(Root != null ? Root.sizeDelta.y : NativeHeight);
                frameImg.color = Color.white;
                frameImg.preserveAspect = false;
            }
            else
            {
                frameImg.color = new Color(0.06f, 0.07f, 0.10f, 0.96f);
                var outline = frameGo.AddComponent<Outline>();
                outline.effectColor = new Color(0.76f, 0.62f, 0.34f, 0.85f);
                outline.effectDistance = new Vector2(1.2f, -1.2f);
            }

            var host = new GameObject("LiquidHost", typeof(RectTransform), typeof(RectMask2D));
            host.transform.SetParent(transform, false);
            var hostRt = (RectTransform)host.transform;
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            ApplyInteriorInsets(hostRt);

            var liqGo = new GameObject("Liquid", typeof(RectTransform), typeof(Image));
            liqGo.transform.SetParent(host.transform, false);
            var liqRt = (RectTransform)liqGo.transform;
            liqRt.anchorMin = Vector2.zero;
            liqRt.anchorMax = Vector2.one;
            liqRt.offsetMin = Vector2.zero;
            liqRt.offsetMax = Vector2.zero;
            _liquidImage = liqGo.GetComponent<Image>();
            _liquidImage.raycastTarget = false;
            _liquidImage.sprite = HudUiKit.WhiteSprite;
            _liquidImage.type = Image.Type.Simple;
            _liquidImage.color = Color.white;
            LiquidMaterial = CreateLiquidMaterial();
            if (LiquidMaterial != null)
                _liquidImage.material = LiquidMaterial;

            // Números por cima da moldura, centrados e com sombra+contorno para ler sobre o líquido.
            var textGo = new GameObject("ValueTxt", typeof(RectTransform));
            textGo.transform.SetParent(transform, false);
            var textRt = (RectTransform)textGo.transform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            ApplyInteriorInsets(textRt); // texto centrado na cavidade, nunca por cima das tampas
            ValueText = textGo.AddComponent<Text>();
            ValueText.font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ValueText.fontSize = ValueFontSize(Root != null ? Root.sizeDelta.y : NativeHeight, fontSize);
            ValueText.fontStyle = FontStyle.Bold;
            ValueText.color = Color.white;
            ValueText.alignment = TextAnchor.MiddleCenter;
            ValueText.horizontalOverflow = HorizontalWrapMode.Wrap;
            ValueText.verticalOverflow = VerticalWrapMode.Truncate;
            ValueText.resizeTextForBestFit = true;
            ValueText.resizeTextMinSize = 8;
            ValueText.resizeTextMaxSize = ValueText.fontSize;
            ValueText.raycastTarget = false;
            var sh = textGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.92f);
            sh.effectDistance = new Vector2(1f, -1f);
            var ol = textGo.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.72f);
            ol.effectDistance = new Vector2(1f, -1f);
            ValueText.text = Kind == LiquidVitalKind.Health ? "1000 / 1000" : "400 / 400";

            PushStaticColors();
        }

        private void ApplyInteriorInsets(RectTransform hostRt)
        {
            float sx = Root != null && Root.rect.width > 1f
                ? Root.rect.width / NativeWidth
                : (Root != null && Root.sizeDelta.x > 1f ? Root.sizeDelta.x / NativeWidth : 1f);
            float sy = Root != null && Root.rect.height > 1f
                ? Root.rect.height / NativeHeight
                : (Root != null && Root.sizeDelta.y > 1f ? Root.sizeDelta.y / NativeHeight : sx);
            // sizeDelta with stretch anchors is the height; width may come from anchors.
            // Prefer sizeDelta when the rect is not yet built (ForceUpdateCanvases later fixes it).
            if (Root != null)
            {
                float w = Root.sizeDelta.x;
                float h = Root.sizeDelta.y;
                if (w > 1f) sx = w / NativeWidth;
                if (h > 1f) sy = h / NativeHeight;
            }
            hostRt.offsetMin = new Vector2(InsetLeft * sx, InsetBottom * sy);
            hostRt.offsetMax = new Vector2(-InsetRight * sx, -InsetTop * sy);
        }

        /// <summary>Multiplicador do 9-slice para as tampas escalarem junto com a altura (arte 915×121).</summary>
        public static float FrameBorderMultiplier(float height) => height > 1f ? NativeHeight / height : 1f;

        /// <summary>Fonte dos números proporcional à cavidade (≈62% da altura interna), 9..16.</summary>
        public static int ValueFontSize(float height, int requested)
        {
            float inner = height * (1f - (InsetTop + InsetBottom) / NativeHeight);
            int fit = Mathf.Clamp(Mathf.RoundToInt(inner * 0.62f), 9, 16);
            return Mathf.Max(9, Mathf.Min(Mathf.Max(requested, fit), fit + 1));
        }

        /// <summary>Recalcula a folga da cavidade depois do layout (canvas já escalado).</summary>
        public void RefreshInsets()
        {
            var host = transform.Find("LiquidHost") as RectTransform;
            if (host == null || Root == null) return;
            float w = Root.rect.width > 1f ? Root.rect.width : Root.sizeDelta.x;
            float h = Root.rect.height > 1f ? Root.rect.height : Root.sizeDelta.y;
            if (w <= 1f || h <= 1f) return;
            float sx = w / NativeWidth;
            float sy = h / NativeHeight;
            host.offsetMin = new Vector2(InsetLeft * sx, InsetBottom * sy);
            host.offsetMax = new Vector2(-InsetRight * sx, -InsetTop * sy);
            if (_frameImage != null && _frameImage.type == Image.Type.Sliced)
                _frameImage.pixelsPerUnitMultiplier = FrameBorderMultiplier(h);
            if (ValueText != null)
            {
                var trt = ValueText.rectTransform;
                trt.offsetMin = host.offsetMin;
                trt.offsetMax = host.offsetMax;
            }
            if (LiquidMaterial != null)
                LiquidMaterial.SetFloat(IdRectAspect, Mathf.Max(0.01f, (w - (InsetLeft + InsetRight) * sx) / Mathf.Max(1f, h - (InsetTop + InsetBottom) * sy)));
        }

        public void Apply(DelayedVitalBarModel bar, LiquidVitalFxModel fx, string text, bool cheap)
        {
            if (text != null && ValueText != null)
                ValueText.text = text;

            if (LiquidMaterial != null && bar != null)
            {
                LiquidMaterial.SetFloat(IdFill, bar.Front);
                LiquidMaterial.SetFloat(IdGhostFill, bar.Ghost);
                LiquidMaterial.SetFloat(IdHealPreview, bar.HealPreviewActive ? 1f : 0f);
                LiquidMaterial.SetColor(IdGhostColor, bar.HealPreviewActive ? HealColor : (Kind == LiquidVitalKind.Health ? HpGhost : MpGhost));
            }

            if (fx != null && LiquidMaterial != null)
            {
                LiquidMaterial.SetFloat(IdSlosh, fx.Slosh);
                LiquidMaterial.SetFloat(IdSloshPhase, fx.SloshPhase);
                LiquidMaterial.SetFloat(IdFlash, fx.Flash);
                LiquidMaterial.SetFloat(IdHealShimmer, fx.HealShimmer);
                LiquidMaterial.SetFloat(IdLowPulse, fx.LowPulse);
                LiquidMaterial.SetFloat(IdAnimTime, fx.AnimTime);
                LiquidMaterial.SetFloat(IdCheap, cheap ? 1f : 0f);
                fx.ShakeOffset(cheap ? 0f : 3.2f, out float sx, out float sy);
                if (Root != null)
                    Root.anchoredPosition = _basePos + new Vector2(sx, sy);
            }
        }

        public void SetBasePosition(Vector2 pos)
        {
            _basePos = pos;
            if (Root != null) Root.anchoredPosition = pos;
        }

        private void PushStaticColors()
        {
            if (LiquidMaterial == null) return;
            bool hp = Kind == LiquidVitalKind.Health;
            LiquidMaterial.SetColor(IdLiquidColor, hp ? HpLiquid : MpLiquid);
            LiquidMaterial.SetColor(IdLiquidDeep, hp ? HpDeep : MpDeep);
            LiquidMaterial.SetColor(IdLiquidHi, hp ? HpHi : MpHi);
            LiquidMaterial.SetColor(IdGhostColor, hp ? HpGhost : MpGhost);
            LiquidMaterial.SetColor(IdHealColor, HealColor);
            LiquidMaterial.SetFloat(IdFill, 1f);
            LiquidMaterial.SetFloat(IdGhostFill, 1f);
            float w = Root != null ? (Root.sizeDelta.x > 1f ? Root.sizeDelta.x : NativeWidth) : NativeWidth;
            float h = Root != null ? (Root.sizeDelta.y > 1f ? Root.sizeDelta.y : NativeHeight) : NativeHeight;
            float sx = w / NativeWidth;
            float sy = h / NativeHeight;
            LiquidMaterial.SetFloat(IdRectAspect, Mathf.Max(0.01f, (w - (InsetLeft + InsetRight) * sx) / Mathf.Max(1f, h - (InsetTop + InsetBottom) * sy)));
        }

        private static Sprite LoadFrameSprite()
        {
            var sprite = Resources.Load<Sprite>(FrameResource);
            if (sprite != null) return sprite;

            var tex = Resources.Load<Texture2D>(FrameResource);
            if (tex == null) return null;
            if (_runtimeSprite != null && _runtimeSprite.texture == tex)
                return _runtimeSprite;
            _runtimeSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(BorderLeft, BorderBottom, BorderRight, BorderTop));
            _runtimeSprite.name = "PD_HudVitalBarFrame";
            return _runtimeSprite;
        }

        private static Material CreateLiquidMaterial()
        {
            var src = Resources.Load<Material>(MaterialResource);
            if (src != null) return new Material(src);

            var shader = Shader.Find(ShaderName);
            if (shader == null) return null;
            return new Material(shader) { name = "PD_LiquidVitalBar_Instance" };
        }

        private void OnDestroy()
        {
            if (LiquidMaterial == null) return;
            if (Application.isPlaying) Destroy(LiquidMaterial);
            else DestroyImmediate(LiquidMaterial);
            LiquidMaterial = null;
        }
    }
}
