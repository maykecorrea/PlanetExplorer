using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Moldura ornamentada cósmica para uGUI (mesma geometria do UI Toolkit, via <see cref="CosmicOrnateMesh"/>):
    /// chanfros, borda dupla ouro + ciano com aura, gemas nos cantos, nebulosa e estrelas. Material UI padrão,
    /// sem textura. Hover/press suavizados aqui; o botão heroico pulsa e tem energia correndo na borda.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CosmicOrnateGraphic : MaskableGraphic
    {
        [SerializeField] CosmicOrnateStyle _ornateStyle = CosmicOrnateStyle.Panel;
        [SerializeField] float _selected;
        [SerializeField] float _dim;
        [SerializeField] float _seed;

        [System.NonSerialized] readonly CosmicOrnateMesh _mesh = new CosmicOrnateMesh();
        float _hover, _press, _hoverTarget, _pressTarget;

        public CosmicOrnateStyle OrnateStyle { get => _ornateStyle; set { if (_ornateStyle != value) { _ornateStyle = value; SetVerticesDirty(); } } }
        public float Selected { get => _selected; set { _selected = Mathf.Clamp01(value); SetVerticesDirty(); } }
        public float Dim { get => _dim; set { _dim = Mathf.Clamp01(value); SetVerticesDirty(); } }
        public float Seed { get => _seed; set { _seed = value; SetVerticesDirty(); } }

        public void SetHover(bool on) => _hoverTarget = on ? 1f : 0f;
        public void SetPressed(bool on) => _pressTarget = on ? 1f : 0f;

        static bool Approach(ref float v, float target, float step)
        {
            if (Mathf.Approximately(v, target)) return false;
            v = Mathf.MoveTowards(v, target, step);
            return true;
        }

        void Update()
        {
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            bool changed = Approach(ref _hover, _hoverTarget, dt * 6.5f) | Approach(ref _press, _pressTarget, dt * 11f);
            if (changed || _ornateStyle == CosmicOrnateStyle.HeroButton) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            var st = new CosmicOrnateState
            {
                Hover = _hover,
                Pressed = _press,
                Selected = _selected,
                Dim = _dim,
                Time = Time.unscaledTime,
                Seed = _seed
            };
            _mesh.Build(r, _ornateStyle, st, true, color);
            int vc = _mesh.Positions.Count;
            if (vc < 3 || vc > 65000) return;
            var normal = Vector3.back;
            var tangent = new Vector4(1f, 0f, 0f, -1f);
            for (int i = 0; i < vc; i++)
            {
                var p = _mesh.Positions[i];
                vh.AddVert(new Vector3(p.x, p.y, 0f), _mesh.Colors[i], Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, normal, tangent);
            }
            var idx = _mesh.Indices;
            for (int i = 0; i + 2 < idx.Count; i += 3) vh.AddTriangle(idx[i], idx[i + 1], idx[i + 2]);
        }

        /// <summary>Filho esticado no retângulo do pai (offsets 0), sem raycast.</summary>
        public static CosmicOrnateGraphic Create(Transform parent, string name, CosmicOrnateStyle ornateStyle, float seed = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var g = go.AddComponent<CosmicOrnateGraphic>();
            g._ornateStyle = ornateStyle;
            g._seed = seed;
            g.raycastTarget = false;
            g.color = Color.white;
            g.SetVerticesDirty();
            return g;
        }

        /// <summary>Moldura como fundo (primeiro filho) do alvo; a Image do alvo fica transparente (continua recebendo clique).</summary>
        public static CosmicOrnateGraphic Behind(Transform target, CosmicOrnateStyle ornateStyle, float seed = 0f)
        {
            if (target == null) return null;
            var img = target.GetComponent<Image>();
            if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
            var g = Create(target, "OrnateFrame", ornateStyle, seed);
            g.transform.SetAsFirstSibling();
            return g;
        }

        /// <summary>Veste um Button uGUI: moldura ornamentada atrás, sem tint de cor e com hover/press animados (escala + aura).</summary>
        public static CosmicOrnateGraphic DressButton(Button button, CosmicOrnateStyle ornateStyle)
        {
            if (button == null) return null;
            var g = Behind(button.transform, ornateStyle);
            button.transition = Selectable.Transition.None;
            var fx = button.GetComponent<CosmicOrnateButtonFx>();
            if (fx == null) fx = button.gameObject.AddComponent<CosmicOrnateButtonFx>();
            fx.Target = g;
            return g;
        }
    }
}
