using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Serviço central de bindings. Todo o input de teclado do jogo deve ler daqui
    /// (<see cref="WasPressed"/> / <see cref="IsHeld"/> / <see cref="KeycapOf"/>), nada de tecla hardcoded.
    /// Persistido por conta em PlayerPrefs (prefixo <see cref="InputBindingMap.PrefsKeyPrefix"/>).
    ///
    /// API para o tutorial (feat/tutorial-intro, branch em andamento):
    /// use <see cref="KeycapOf"/> e <see cref="FormatInteractPrompt"/> para mostrar a tecla ATUAL
    /// (ex. GameInputBindings.KeycapOf(GameInputAction.Interact) no passo "Abrir o baú"),
    /// em vez de literais "F", "R" ou "1 a 4". <see cref="Changed"/> avisa quando o jogador remapeia.
    /// </summary>
    public static class GameInputBindings
    {
        public static event Action Changed;

        public static InputBindingMap Map { get; private set; } = new InputBindingMap();
        public static string AccountId { get; private set; } = InputBindingMap.DefaultAccountId;
        public static IInputBindingStore Store { get; private set; } = new PlayerPrefsInputBindingStore();

        /// <summary>True enquanto a aba Atalhos espera uma tecla (os atalhos do jogo não disparam).</summary>
        public static bool IsListening { get; private set; }
        public static GameInputAction ListeningAction { get; private set; }

        public static void UseStore(IInputBindingStore store, string accountId = null)
        {
            Store = store ?? new PlayerPrefsInputBindingStore();
            LoadForAccount(accountId ?? AccountId);
        }

        public static void LoadForAccount(string accountId)
        {
            AccountId = string.IsNullOrWhiteSpace(accountId) ? InputBindingMap.DefaultAccountId : accountId;
            if (Store == null) Store = new PlayerPrefsInputBindingStore();
            Map = new InputBindingMap();
            Map.LoadJson(Store.Load(AccountId));
            Changed?.Invoke();
        }

        public static void Save()
        {
            if (Store == null) Store = new PlayerPrefsInputBindingStore();
            Store.Save(AccountId, Map.ToJson(AccountId));
        }

        public static void RestoreDefaultsAndSave()
        {
            Map.RestoreDefaults();
            Save();
            Changed?.Invoke();
        }

        public static Key GetKey(GameInputAction action) => Map.GetKey(action);
        public static string KeycapOf(GameInputAction action) => Map.KeycapOf(action);
        public static string FormatInteractPrompt(string verb) =>
            InputBindingMap.FormatInteractPrompt(KeycapOf(GameInputAction.Interact), verb);

        public static bool TryRebind(GameInputAction action, Key key, out GameInputAction conflict)
        {
            bool ok = Map.TryRebind(action, key, out conflict);
            if (ok)
            {
                Save();
                Changed?.Invoke();
            }
            return ok;
        }

        public static void ConfirmSwap(GameInputAction action, Key newKey, GameInputAction conflict)
        {
            Map.TakeAndGiveBack(action, newKey, conflict);
            Save();
            Changed?.Invoke();
        }

        public static void BeginListen(GameInputAction action)
        {
            IsListening = true;
            ListeningAction = action;
        }

        public static void CancelListen()
        {
            IsListening = false;
        }

        /// <summary>Consome a próxima tecla se estiver em modo de escuta. True se uma tecla foi capturada (ou Esc cancelou).</summary>
        public static bool TryCaptureListenKey(out Key captured, out bool cancelled)
        {
            captured = Key.None;
            cancelled = false;
            if (!IsListening) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;

            if (kb.escapeKey.wasPressedThisFrame && ListeningAction != GameInputAction.Cancel)
            {
                CancelListen();
                cancelled = true;
                return true;
            }

            foreach (Key key in Enum.GetValues(typeof(Key)))
            {
                if (!IsValidBindKey(key)) continue;
                UnityEngine.InputSystem.Controls.KeyControl ctrl;
                try { ctrl = kb[key]; }
                catch (ArgumentOutOfRangeException) { continue; }
                if (ctrl == null || !ctrl.wasPressedThisFrame) continue;
                captured = key;
                return true;
            }
            return false;
        }

        public static bool IsValidBindKey(Key key)
        {
            if (key == Key.None || key == Key.IMESelected) return false;
            string n = key.ToString();
            if (n.StartsWith("IME", StringComparison.Ordinal) || n.StartsWith("OEM", StringComparison.Ordinal)) return false;
            return true;
        }

        public static bool WasPressed(GameInputAction action)
        {
            if (IsListening) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            return KeyWasPressed(kb, Map.GetKey(action));
        }

        public static bool IsHeld(GameInputAction action)
        {
            if (IsListening) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            return KeyIsHeld(kb, Map.GetKey(action));
        }

        public static bool KeyWasPressed(Keyboard kb, Key key)
        {
            if (kb == null) return false;
            if (ControlPressedThisFrame(kb, key)) return true;
            switch (key)
            {
                case Key.Digit1: return ControlPressedThisFrame(kb, Key.Numpad1);
                case Key.Digit2: return ControlPressedThisFrame(kb, Key.Numpad2);
                case Key.Digit3: return ControlPressedThisFrame(kb, Key.Numpad3);
                case Key.Digit4: return ControlPressedThisFrame(kb, Key.Numpad4);
                case Key.Digit5: return ControlPressedThisFrame(kb, Key.Numpad5);
                case Key.Digit6: return ControlPressedThisFrame(kb, Key.Numpad6);
                case Key.Digit7: return ControlPressedThisFrame(kb, Key.Numpad7);
                case Key.Digit8: return ControlPressedThisFrame(kb, Key.Numpad8);
                case Key.Digit9: return ControlPressedThisFrame(kb, Key.Numpad9);
                case Key.Digit0: return ControlPressedThisFrame(kb, Key.Numpad0);
                case Key.LeftShift: return ControlPressedThisFrame(kb, Key.RightShift);
                case Key.RightShift: return ControlPressedThisFrame(kb, Key.LeftShift);
                case Key.LeftCtrl: return ControlPressedThisFrame(kb, Key.RightCtrl);
                case Key.RightCtrl: return ControlPressedThisFrame(kb, Key.LeftCtrl);
                case Key.LeftAlt: return ControlPressedThisFrame(kb, Key.RightAlt);
                case Key.RightAlt: return ControlPressedThisFrame(kb, Key.LeftAlt);
                case Key.Enter: return ControlPressedThisFrame(kb, Key.NumpadEnter);
                case Key.NumpadEnter: return ControlPressedThisFrame(kb, Key.Enter);
            }
            return false;
        }

        public static bool KeyIsHeld(Keyboard kb, Key key)
        {
            if (kb == null) return false;
            if (ControlHeld(kb, key)) return true;
            switch (key)
            {
                case Key.LeftShift: return ControlHeld(kb, Key.RightShift);
                case Key.RightShift: return ControlHeld(kb, Key.LeftShift);
                case Key.LeftCtrl: return ControlHeld(kb, Key.RightCtrl);
                case Key.RightCtrl: return ControlHeld(kb, Key.LeftCtrl);
                case Key.LeftAlt: return ControlHeld(kb, Key.RightAlt);
                case Key.RightAlt: return ControlHeld(kb, Key.LeftAlt);
                case Key.Enter: return ControlHeld(kb, Key.NumpadEnter);
            }
            return false;
        }

        private static bool ControlPressedThisFrame(Keyboard kb, Key key)
        {
            try
            {
                var c = kb[key];
                return c != null && c.wasPressedThisFrame;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static bool ControlHeld(Keyboard kb, Key key)
        {
            try
            {
                var c = kb[key];
                return c != null && c.isPressed;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }
    }

    public sealed class PlayerPrefsInputBindingStore : IInputBindingStore
    {
        public string Load(string accountId) =>
            PlayerPrefs.GetString(InputBindingMap.PrefsKeyPrefix + (accountId ?? InputBindingMap.DefaultAccountId), "");

        public void Save(string accountId, string json)
        {
            PlayerPrefs.SetString(InputBindingMap.PrefsKeyPrefix + (accountId ?? InputBindingMap.DefaultAccountId), json ?? "");
            PlayerPrefs.Save();
        }
    }
}
