using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Espaço nunca confirma a UI (t536u, follow-up). Com um menu aberto e um botão focado, Espaço
    /// atacaria E ativaria o botão (submit padrão do Input System inclui Espaço). Submit da UI fica
    /// só com Enter / NumpadEnter, clique e F nos painéis. Espaço continua sendo ataque.
    /// </summary>
    public static class UiSubmitKeyRules
    {
        /// <summary>Tecla de teclado que a UI usa como submit. Espaço não entra.</summary>
        public static bool IsKeyboardUiSubmit(Key key) =>
            key == Key.Enter || key == Key.NumpadEnter;

        /// <summary>Espaço nunca ativa o botão focado, com ou sem menu aberto.</summary>
        public static bool DoesSpaceActivateFocusedButton(bool menuOpen, bool buttonFocused) => false;

        /// <summary>
        /// Com menu de gameplay aberto, Espaço ainda ataca — mesmo com um botão focado —
        /// desde que não esteja digitando num campo de texto.
        /// </summary>
        public static bool DoesSpaceAttackWhileMenuOpen(bool menuOpen, bool buttonFocused, bool textFieldFocused) =>
            menuOpen && !textFieldFocused;

        /// <summary>
        /// True se o path de binding do Input System incluir Espaço como Submit.
        /// <c>*/{Submit}</c> e <c>&lt;Keyboard&gt;/{Submit}</c> puxam Espaço (uso Submit do teclado).
        /// <c>&lt;Gamepad&gt;/{Submit}</c> (A / cruz) pode ficar.
        /// </summary>
        public static bool IsSpaceSubmitBindingPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.Replace("\\", "/").ToLowerInvariant();
            if (p.IndexOf("space") >= 0) return true;
            if (p.IndexOf("{submit}") < 0) return false;
            // Coringa ou teclado: inclui Espaço. Gamepad/joystick não.
            if (p.IndexOf("gamepad") >= 0 || p.IndexOf("joystick") >= 0 || p.IndexOf("xr") >= 0)
                return false;
            return p.IndexOf('*') >= 0 || p.IndexOf("keyboard") >= 0 || p.Trim() == "*/{submit}" || p.Trim() == "/{submit}";
        }

        /// <summary>A lista de bindings de Submit está correta: tem Enter e nenhum path de Espaço.</summary>
        public static bool SubmitBindingsExcludeSpaceAndIncludeEnter(string[] paths)
        {
            if (paths == null || paths.Length == 0) return false;
            bool hasEnter = false;
            for (int i = 0; i < paths.Length; i++)
            {
                string p = paths[i];
                if (IsSpaceSubmitBindingPath(p)) return false;
                if (!string.IsNullOrEmpty(p) && p.ToLowerInvariant().IndexOf("enter") >= 0)
                    hasEnter = true;
            }
            return hasEnter;
        }

        /// <summary>
        /// Tira Espaço do Submit do módulo (o default <c>*/{Submit}</c> inclui Espaço) e garante Enter / NumpadEnter / A do gamepad.
        /// Idempotente. Sem efeito se <paramref name="module"/> for null.
        /// </summary>
        public static void StripSpaceFromUiSubmit(InputSystemUIInputModule module)
        {
            if (module == null) return;
            if (module.submit == null || module.submit.action == null)
                module.AssignDefaultActions();
            var action = module.submit != null ? module.submit.action : null;
            if (action == null) return;

            bool changed = false;
            bool wasEnabled = action.enabled;
            for (int i = action.bindings.Count - 1; i >= 0; i--)
            {
                if (!IsSpaceSubmitBindingPath(action.bindings[i].path)) continue;
                if (wasEnabled && !changed) { action.Disable(); changed = true; }
                action.ChangeBinding(i).Erase();
                changed = true;
            }

            if (!HasPathContaining(action, "enter"))
            {
                if (wasEnabled && !changed) action.Disable();
                action.AddBinding("<Keyboard>/enter");
                action.AddBinding("<Keyboard>/numpadEnter");
                changed = true;
            }
            if (!HasPathContaining(action, "gamepad") && !HasPathContaining(action, "buttonSouth"))
            {
                if (wasEnabled && !changed) action.Disable();
                action.AddBinding("<Gamepad>/buttonSouth");
                changed = true;
            }

            if (changed && wasEnabled && !action.enabled) action.Enable();
        }

        public static string[] GetSubmitBindingPaths(InputSystemUIInputModule module)
        {
            var action = module != null && module.submit != null ? module.submit.action : null;
            if (action == null) return System.Array.Empty<string>();
            var list = action.bindings;
            var paths = new string[list.Count];
            for (int i = 0; i < list.Count; i++) paths[i] = list[i].path;
            return paths;
        }

        private static bool HasPathContaining(InputAction action, string token)
        {
            string t = token.ToLowerInvariant();
            var list = action.bindings;
            for (int i = 0; i < list.Count; i++)
            {
                string p = list[i].path;
                if (!string.IsNullOrEmpty(p) && p.ToLowerInvariant().IndexOf(t) >= 0) return true;
            }
            return false;
        }
    }
}
