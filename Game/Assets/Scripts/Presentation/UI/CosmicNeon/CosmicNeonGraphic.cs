using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    public enum CosmicNeonStyle
    {
        Panel = 0,
        Bar = 1,
        Keycap = 2,
        ScrollThumb = 3,
        ScrollTrack = 4,
        Tile = 5,
        Button = 6,
        Tab = 7,
        TitleUnderline = 8,
        Card = 9
    }

    public enum CosmicNeonState
    {
        Normal = 0,
        Hover = 1,
        Selected = 2
    }

    /// <summary>
    /// Peça visual da moldura cósmica neon para uGUI: um único quad (rect + margem de glow) desenhado pelo shader
    /// UI/PD/CosmicNeon. Estilo, estado, tamanho e chanfro vão por vértice (uv1/uv2), então TODOS compartilham
    /// um material e batem no mesmo lote. Mudar estado só refaz 4 vértices; a animação é 100% shader.
    /// Uso: <c>CosmicNeonGraphic.Create(parent, "Frame", CosmicNeonStyle.Panel)</c> esticado no rect alvo.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CosmicNeonGraphic : MaskableGraphic
    {
        [SerializeField] CosmicNeonStyle _style = CosmicNeonStyle.Panel;
        [SerializeField] CosmicNeonState _state = CosmicNeonState.Normal;
        [SerializeField] float _radius = -1f;
        [SerializeField] float _glowPad = -1f;
        [SerializeField] float _seed;
        [SerializeField] float _intensity = 1f;

        public CosmicNeonStyle Style { get => _style; set { if (_style != value) { _style = value; SetVerticesDirty(); } } }
        public CosmicNeonState State { get => _state; set { if (_state != value) { _state = value; SetVerticesDirty(); } } }
        public float Radius { get => _radius; set { if (!Mathf.Approximately(_radius, value)) { _radius = value; SetVerticesDirty(); } } }
        public float GlowPad { get => _glowPad; set { if (!Mathf.Approximately(_glowPad, value)) { _glowPad = value; SetVerticesDirty(); } } }
        public float Seed { get => _seed; set { if (!Mathf.Approximately(_seed, value)) { _seed = value; SetVerticesDirty(); } } }
        public float Intensity { get => _intensity; set { if (!Mathf.Approximately(_intensity, value)) { _intensity = value; SetVerticesDirty(); } } }

        public float EffectiveRadius => _radius >= 0f ? _radius : DefaultRadius(_style);
        public float EffectiveGlowPad => _glowPad >= 0f ? _glowPad : DefaultGlowPad(_style);

        public override Material defaultMaterial => CosmicNeonTheme.SharedMaterial != null ? CosmicNeonTheme.SharedMaterial : base.defaultMaterial;

        public static float DefaultRadius(CosmicNeonStyle s)
        {
            switch (s)
            {
                case CosmicNeonStyle.Panel: return CosmicNeonTheme.PanelChamfer;
                case CosmicNeonStyle.Card: return 8f;
                case CosmicNeonStyle.Tile: return 7f;
                case CosmicNeonStyle.Button: return 8f;
                case CosmicNeonStyle.Keycap: return 4f;
                case CosmicNeonStyle.Tab: return 4f;
                case CosmicNeonStyle.Bar: return 3f;
                case CosmicNeonStyle.ScrollThumb:
                case CosmicNeonStyle.ScrollTrack: return 99f;
                default: return 0f;
            }
        }

        public static float DefaultGlowPad(CosmicNeonStyle s)
        {
            switch (s)
            {
                case CosmicNeonStyle.Panel: return CosmicNeonTheme.PanelGlowPad;
                case CosmicNeonStyle.Button: return 12f;
                case CosmicNeonStyle.Tile:
                case CosmicNeonStyle.Card: return 8f;
                case CosmicNeonStyle.Keycap:
                case CosmicNeonStyle.Tab:
                case CosmicNeonStyle.ScrollThumb: return 6f;
                case CosmicNeonStyle.TitleUnderline: return 8f;
                default: return 2f;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureCanvasChannels();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnsureCanvasChannels();
        }

        /// <summary>O canvas precisa repassar uv1/uv2 ao shader (sem isso os parâmetros chegam zerados).</summary>
        void EnsureCanvasChannels()
        {
            var c = canvas;
            if (c == null) return;
            var root = c.rootCanvas != null ? c.rootCanvas : c;
            const AdditionalCanvasShaderChannels need = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            if ((root.additionalShaderChannels & need) != need) root.additionalShaderChannels |= need;
            if (c != root && (c.additionalShaderChannels & need) != need) c.additionalShaderChannels |= need;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float w = Mathf.Max(1f, r.width);
            float h = Mathf.Max(1f, r.height);
            float pad = Mathf.Max(0f, EffectiveGlowPad);
            float rad = Mathf.Max(0f, EffectiveRadius);
            if (_style == CosmicNeonStyle.TitleUnderline) rad = 0f;
            var uv1 = new Vector4(w, h, pad, rad);
            var uv2 = new Vector4((float)_style, (float)_state, _seed, _intensity);
            Color32 c = color;
            float x0 = r.xMin - pad, x1 = r.xMax + pad, y0 = r.yMin - pad, y1 = r.yMax + pad;
            AddVert(vh, new Vector3(x0, y0), c, new Vector4(0f, 0f, 0f, 0f), uv1, uv2);
            AddVert(vh, new Vector3(x0, y1), c, new Vector4(0f, 1f, 0f, 0f), uv1, uv2);
            AddVert(vh, new Vector3(x1, y1), c, new Vector4(1f, 1f, 0f, 0f), uv1, uv2);
            AddVert(vh, new Vector3(x1, y0), c, new Vector4(1f, 0f, 0f, 0f), uv1, uv2);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        static void AddVert(VertexHelper vh, Vector3 pos, Color32 c, Vector4 uv0, Vector4 uv1, Vector4 uv2)
        {
            vh.AddVert(pos, c, uv0, uv1, uv2, Vector4.zero, Vector3.back, new Vector4(1f, 0f, 0f, -1f));
        }

        /// <summary>Cria um filho esticado (offsets 0) com o estilo pedido. raycastTarget desligado por padrão.</summary>
        public static CosmicNeonGraphic Create(Transform parent, string name, CosmicNeonStyle style, float seed = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var g = go.AddComponent<CosmicNeonGraphic>();
            g._style = style;
            g._seed = seed;
            g.raycastTarget = false;
            g.color = Color.white;
            return g;
        }
    }
}
