using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Superfície procedural do tema cósmico para uGUI (shader UI/PD/CosmicAura): vidro com nebulosa e estrelas,
    /// borda neon chanfrada com cometas, aura externa pulsante, gemas nos chanfros, botão de energia.
    /// A malha cresce <see cref="GlowPad"/> para fora do RectTransform (a aura não altera o layout nem o raycast).
    /// <see cref="Graphic.color"/> = cor de destaque (alpha = opacidade geral).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CosmicAuraGraphic : MaskableGraphic
    {
        private static Material _sharedMaterial;
        private static bool _materialTried;

        [SerializeField] private CosmicSurface _surface = CosmicSurface.Panel;
        [SerializeField] private float _chamfer = -1f;
        [SerializeField] private float _glowPad = -1f;
        [SerializeField] private float _hover;

        public CosmicSurface Surface { get => _surface; set { if (_surface != value) { _surface = value; SetVerticesDirty(); } } }
        public float Chamfer { get => _chamfer; set { if (!Mathf.Approximately(_chamfer, value)) { _chamfer = value; SetVerticesDirty(); } } }
        public float GlowPad { get => _glowPad; set { if (!Mathf.Approximately(_glowPad, value)) { _glowPad = value; SetVerticesDirty(); } } }
        /// <summary>0..1: realce de hover (aura e brilho sobem).</summary>
        public float Hover { get => _hover; set { value = Mathf.Clamp01(value); if (!Mathf.Approximately(_hover, value)) { _hover = value; SetVerticesDirty(); } } }

        public float EffectiveChamfer => _chamfer >= 0f ? _chamfer : CosmicTheme.DefaultChamfer(_surface);
        public float EffectiveGlowPad => _glowPad >= 0f ? _glowPad : CosmicTheme.DefaultGlow(_surface);

        public static Material SharedMaterial
        {
            get
            {
                if (_sharedMaterial == null && !_materialTried)
                {
                    _materialTried = true;
                    var shader = Resources.Load<Shader>(CosmicTheme.ShaderResource);
                    if (shader == null) shader = Shader.Find(CosmicTheme.ShaderName);
                    if (shader != null && shader.isSupported)
                    {
                        _sharedMaterial = new Material(shader) { name = "PD_CosmicAura (runtime)" };
                        _sharedMaterial.SetFloat("_Cheap", HudUiKit.CheapMotion ? 1f : 0f);
                    }
                }
                return _sharedMaterial;
            }
        }

        /// <summary>True quando o shader está disponível (senão cai no material padrão sem quebrar a UI).</summary>
        public static bool ShaderAvailable => SharedMaterial != null;

        public static void ResetForTests() { _sharedMaterial = null; _materialTried = false; }

        public override Material defaultMaterial => SharedMaterial != null ? SharedMaterial : base.defaultMaterial;

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureShaderChannels();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnsureShaderChannels();
        }

        private void EnsureShaderChannels()
        {
            var c = canvas;
            if (c == null) return;
            var root = c.rootCanvas != null ? c.rootCanvas : c;
            const AdditionalCanvasShaderChannels need =
                AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            if ((root.additionalShaderChannels & need) != need) root.additionalShaderChannels |= need;
            if (c != root && (c.additionalShaderChannels & need) != need) c.additionalShaderChannels |= need;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0.5f || r.height <= 0.5f) return;

            float gp = Mathf.Max(0f, EffectiveGlowPad);
            Vector2 c = r.center;
            Vector2 half = new Vector2(r.width * 0.5f, r.height * 0.5f);
            float cham = CosmicTheme.ClampChamfer(EffectiveChamfer, r.width, r.height);
            Vector2 ext = half + new Vector2(gp, gp);

            Color32 col = color;
            var uv1 = new Vector4(half.x, half.y, 0f, 0f);
            var uv2 = new Vector4(cham, Mathf.Max(0.5f, gp), 0f, 0f);
            var uv3 = new Vector4((float)(int)_surface, _hover, 0f, 0f);

            AddVert(vh, c, new Vector2(-ext.x, -ext.y), col, uv1, uv2, uv3);
            AddVert(vh, c, new Vector2(-ext.x, ext.y), col, uv1, uv2, uv3);
            AddVert(vh, c, new Vector2(ext.x, ext.y), col, uv1, uv2, uv3);
            AddVert(vh, c, new Vector2(ext.x, -ext.y), col, uv1, uv2, uv3);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        private static void AddVert(VertexHelper vh, Vector2 center, Vector2 local, Color32 col, Vector4 uv1, Vector4 uv2, Vector4 uv3)
        {
            var v = UIVertex.simpleVert;
            v.position = new Vector3(center.x + local.x, center.y + local.y, 0f);
            v.color = col;
            v.uv0 = new Vector4(local.x, local.y, 0f, 0f);
            v.uv1 = uv1;
            v.uv2 = uv2;
            v.uv3 = uv3;
            vh.AddVert(v);
        }

        /// <summary>Cria a superfície esticada no pai, atrás dos irmãos (primeiro filho).</summary>
        public static CosmicAuraGraphic AddBehind(Transform parent, CosmicSurface surface, Color accent, string name = "CosmicAura")
        {
            if (parent == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(CosmicAuraGraphic));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var g = go.GetComponent<CosmicAuraGraphic>();
            g._surface = surface;
            g.color = accent;
            g.raycastTarget = false;
            // Sem o shader (plataforma sem suporte), a malha viraria um retângulo chapado: desliga.
            g.enabled = ShaderAvailable;
            return g;
        }
    }
}
