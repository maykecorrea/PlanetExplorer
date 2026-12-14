using UnityEngine;
using UnityEngine.EventSystems;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Hover/press do botão ornamentado: aura na moldura + leve escala.</summary>
    [DisallowMultipleComponent]
    public sealed class CosmicOrnateButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public CosmicOrnateGraphic Target;
        public float HoverScale = 1.035f;
        public float PressScale = 0.965f;

        bool _over, _down;
        float _scale = 1f;
        Vector3 _baseScale = Vector3.one;

        void Awake() => _baseScale = transform.localScale;

        public void OnPointerEnter(PointerEventData eventData) { _over = true; if (Target != null) Target.SetHover(true); }
        public void OnPointerExit(PointerEventData eventData) { _over = false; _down = false; if (Target != null) { Target.SetHover(false); Target.SetPressed(false); } }
        public void OnPointerDown(PointerEventData eventData) { _down = true; if (Target != null) Target.SetPressed(true); }
        public void OnPointerUp(PointerEventData eventData) { _down = false; if (Target != null) Target.SetPressed(false); }

        void Update()
        {
            float goal = _down ? PressScale : (_over ? HoverScale : 1f);
            if (Mathf.Approximately(_scale, goal)) return;
            _scale = Mathf.MoveTowards(_scale, goal, Mathf.Min(0.1f, Time.unscaledDeltaTime) * 0.9f);
            transform.localScale = _baseScale * _scale;
        }

        void OnDisable()
        {
            _over = false;
            _down = false;
            _scale = 1f;
            transform.localScale = _baseScale;
            if (Target != null) { Target.SetHover(false); Target.SetPressed(false); }
        }
    }
}
