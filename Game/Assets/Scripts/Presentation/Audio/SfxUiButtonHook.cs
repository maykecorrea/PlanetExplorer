using UnityEngine;
using UnityEngine.EventSystems;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Som de botão uGUI (hover + clique), posto em runtime pelo SfxEventRouter em cada Button que ainda não tem som
    /// próprio. Não troca o onClick nem consome eventos: só escuta.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SfxUiButtonHook : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        private UnityEngine.UI.Selectable _selectable;

        private void Awake() => _selectable = GetComponent<UnityEngine.UI.Selectable>();

        private bool Usable => _selectable == null || (_selectable.IsInteractable() && _selectable.isActiveAndEnabled);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Usable) return;
            SfxEventRouter.Instance?.PlayUiHover(Unity67IdCompat.LegacyInstanceId(gameObject));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (!Usable) return;
            SfxEventRouter.Instance?.PlayUiClick(SfxEventRouter.LooksLikeTab(gameObject.name));
        }
    }
}
