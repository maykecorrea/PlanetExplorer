using System;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Cartão do herói clicável (HUD, topo-esquerdo): hover acende a aura e dá um leve "pop";
    /// clique esquerdo abre/fecha a ficha do herói (mesma ação da tecla C, via <see cref="GameplayShortcutRouter.RequestHeroMenu"/>);
    /// clique direito abre o seletor de retrato (antes era o clique no retrato).
    /// </summary>
    public sealed class HeroIdentityCardInteraction : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        /// <summary>Testes/captura podem trocar a ação do clique. Null = abrir a ficha pela cena ativa.</summary>
        public static Func<bool> OpenMenuOverride;

        public CosmicNeonGraphic Aura;
        public bool IsHovered { get; private set; }
        public float HoverAmount => _hover;
        public int MenuRequests { get; private set; }

        private float _hover;

        public void OnPointerEnter(PointerEventData eventData) => IsHovered = true;
        public void OnPointerExit(PointerEventData eventData) => IsHovered = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
            {
                CharacterPortraitView.RaisePickerRequest();
                return;
            }
            OpenMenu();
        }

        /// <summary>Abre a ficha do herói. Retorna true se alguma cena atendeu.</summary>
        public bool OpenMenu()
        {
            MenuRequests++;
            var ov = OpenMenuOverride;
            if (ov != null) return ov();
            return GameplayShortcutRouter.RequestHeroMenu();
        }

        public void SetHoverForCapture(bool on)
        {
            IsHovered = on;
            _hover = on ? 1f : 0f;
            Apply();
        }

        private void Update()
        {
            float target = IsHovered ? 1f : 0f;
            _hover = HudUiKit.CheapMotion ? target : Mathf.MoveTowards(_hover, target, Time.unscaledDeltaTime * 6f);
            Apply();
        }

        private void Apply()
        {
            if (Aura != null)
            {
                Aura.State = _hover > 0.5f ? CosmicNeonState.Hover : CosmicNeonState.Normal;
                Aura.Intensity = 1f + 0.35f * _hover;
            }
            float s = 1f + 0.015f * _hover;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
