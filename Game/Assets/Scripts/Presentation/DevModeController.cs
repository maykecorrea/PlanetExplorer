using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador global do Modo DEV / ADM do Planet Discover.
    /// - Por padrão inicia SEMPRE DESLIGADO (`IsDevModeEnabled == false`) para garantir um fluxo
    ///   100% limpo de produto final ao jogador (sem botões de Arena Branca, Pular Fase, 34 Classes ou Painel ADM).
    /// - Atalho secreto de desenvolvedor: tecla `F10` ou combinação `Ctrl + Shift + D`.
    /// </summary>
    public static class DevModeController
    {
        public const string DevShortcutLabel = "F10 / Ctrl+Shift+D";

        public static bool IsDevModeEnabled { get; private set; }
        public static event Action<bool> OnDevModeChanged;

        public static void SetDevMode(bool enabled)
        {
            if (IsDevModeEnabled == enabled) return;
            IsDevModeEnabled = enabled;
            OnDevModeChanged?.Invoke(IsDevModeEnabled);
        }

        public static bool ToggleDevMode()
        {
            SetDevMode(!IsDevModeEnabled);
            return IsDevModeEnabled;
        }

        /// <summary>
        /// Verifica no frame atual se a tecla secreta DEV (`F10` ou `Ctrl + Shift + D`) foi pressionada.
        /// Retorna `true` apenas no frame em que houve alternância.
        /// </summary>
        public static bool PollDevHotkeyToggle()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;

            bool f10 = kb.f10Key != null && kb.f10Key.wasPressedThisFrame;
            bool ctrlShiftD = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
                              && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
                              && kb.dKey.wasPressedThisFrame;

            if (f10 || ctrlShiftD)
            {
                ToggleDevMode();
                return true;
            }
            return false;
        }

        public static void ApplyDevVisibility(VisualElement element, bool extraCondition = true)
        {
            if (element == null) return;
            bool visible = IsDevModeEnabled && extraCondition;
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static void ApplyDevVisibility(GameObject obj, bool extraCondition = true)
        {
            if (obj == null) return;
            bool visible = IsDevModeEnabled && extraCondition;
            if (obj.activeSelf != visible)
                obj.SetActive(visible);
        }
    }
}
