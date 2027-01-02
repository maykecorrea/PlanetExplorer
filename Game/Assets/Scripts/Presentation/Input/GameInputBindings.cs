using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;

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
        private static bool _sceneHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsListening = false;
            ListeningAction = default;
            _textFocusFrame = -1;
            _textFocusCached = false;
            _sceneHooked = false;
            EnsureSceneHook();
        }

        private static void EnsureSceneHook()
        {
            if (_sceneHooked) return;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _sceneHooked = true;
        }

        private static void OnSceneUnloaded(Scene _)
        {
            CancelListen();
            ResetTextFocusCacheForTests();
        }

        public static void UseStore(IInputBindingStore store, string accountId = null)
        {
            Store = store ?? new PlayerPrefsInputBindingStore();
            LoadForAccount(accountId ?? AccountId);
        }

        public static void LoadForAccount(string accountId)
        {
            AccountId = string.IsNullOrWhiteSpace(accountId) ? InputBindingMap.DefaultAccountId : accountId;
            PlanetDiscover.Presentation.UI.UserTutorialPersistence.SetActiveAccount(AccountId);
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
            EnsureSceneHook();
            IsListening = true;
            ListeningAction = action;
        }

        public static void CancelListen()
        {
            IsListening = false;
            ListeningAction = default;
        }

        /// <summary>Cancela o modo de escuta caso não exista painel de Configurações ativo na cena.</summary>
        public static bool ClearStuckListenIfNoSettings()
        {
            if (!IsListening) return false;
            try
            {
                var panels = UnityEngine.Object.FindObjectsByType<PlanetDiscover.Presentation.UI.SettingsModalPanel>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                if (panels == null || panels.Length == 0)
                {
                    CancelListen();
                    return true;
                }
            }
            catch (System.Exception)
            {
                return false;
            }
            return false;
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

        private static int _textFocusFrame = -1;
        private static bool _textFocusCached;

        /// <summary>
        /// True só quando um TextField UITK, InputField uGUI ou TMP_InputField está de fato com o foco.
        /// Um painel aberto ou um Text solto não conta — os atalhos do jogo continuam valendo.
        /// </summary>
        public static bool IsTextInputFocused()
        {
            int frame = Time.frameCount;
            if (frame == _textFocusFrame) return _textFocusCached;
            _textFocusFrame = frame;
            _textFocusCached = DetectTextInputFocus();
            return _textFocusCached;
        }

        /// <summary>Zera o cache (testes EditMode).</summary>
        public static void ResetTextFocusCacheForTests()
        {
            _textFocusFrame = -1;
            _textFocusCached = false;
        }

        private static bool DetectTextInputFocus()
        {
            try
            {
                var ev = EventSystem.current;
                if (ev != null && ev.currentSelectedGameObject != null)
                {
                    var go = ev.currentSelectedGameObject;
                    if (go.activeInHierarchy)
                    {
                        var legacyInput = go.GetComponent<InputField>();
                        if (legacyInput != null && legacyInput.isActiveAndEnabled && legacyInput.interactable && !legacyInput.readOnly) return true;
                        var tmp = go.GetComponent("TMPro.TMP_InputField") as Behaviour;
                        if (tmp != null && tmp.isActiveAndEnabled) return true;
                    }
                }

                var docs = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (docs == null) return false;
                for (int i = 0; i < docs.Length; i++)
                {
                    var doc = docs[i];
                    if (doc == null || !doc.isActiveAndEnabled) continue;
                    var focused = doc.rootVisualElement?.panel?.focusController?.focusedElement;
                    if (IsUiToolkitTextInput(focused)) return true;
                }
            }
            catch (System.Exception)
            {
                return false;
            }
            return false;
        }

        private static bool IsUiToolkitTextInput(Focusable focused)
        {
            if (focused == null) return false;
            var ve = focused as VisualElement;
            if (ve == null) return false;
            // Elemento oculto, desabilitado ou fora da árvore visível nunca pode travar atalhos do jogo (ex.: tecla [F] na caverna).
            if (ve.panel == null || !ve.visible || !ve.enabledInHierarchy) return false;

            bool isText = false;
            var cur = ve;
            while (cur != null)
            {
                var rs = cur.resolvedStyle;
                if (rs.display == DisplayStyle.None
                    || rs.visibility == Visibility.Hidden
                    || rs.opacity <= 0.01f
                    || !cur.visible)
                    return false;

                if (cur is TextField tf)
                {
                    if (tf.isReadOnly || tf.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (cur is IntegerField intF)
                {
                    if (intF.isReadOnly || intF.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (cur is FloatField floatF)
                {
                    if (floatF.isReadOnly || floatF.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (cur is LongField longF)
                {
                    if (longF.isReadOnly || longF.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (cur is DoubleField doubleF)
                {
                    if (doubleF.isReadOnly || doubleF.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (cur is Hash128Field hashF)
                {
                    if (hashF.isReadOnly || hashF.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                else if (!isText && (cur.ClassListContains("unity-base-text-field")
                    || cur.ClassListContains("unity-base-text-field__input")))
                {
                    if (cur.pickingMode == PickingMode.Ignore) return false;
                    isText = true;
                }
                cur = cur.parent;
            }
            return isText;
        }

        public static bool WasPressed(GameInputAction action)
        {
            if (IsListening) return false;
            if (IsTextInputFocused()) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            return KeyWasPressed(kb, Map.GetKey(action));
        }

        public static bool IsHeld(GameInputAction action)
        {
            if (IsListening) return false;
            if (IsTextInputFocused()) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (KeyIsHeld(kb, Map.GetKey(action))) return true;
            // Atalho extra documentado: Alt também segura o passo (Walk).
            if (action == GameInputAction.Walk
                && (KeyIsHeld(kb, Key.LeftAlt) || KeyIsHeld(kb, Key.RightAlt)))
                return true;
            return false;
        }

        public static bool WasReleased(GameInputAction action)
        {
            if (IsListening) return false;
            if (IsTextInputFocused()) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            return KeyWasReleased(kb, Map.GetKey(action));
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

        public static bool KeyWasReleased(Keyboard kb, Key key)
        {
            if (kb == null) return false;
            if (ControlReleasedThisFrame(kb, key)) return true;
            switch (key)
            {
                case Key.Digit1: return ControlReleasedThisFrame(kb, Key.Numpad1);
                case Key.Digit2: return ControlReleasedThisFrame(kb, Key.Numpad2);
                case Key.Digit3: return ControlReleasedThisFrame(kb, Key.Numpad3);
                case Key.Digit4: return ControlReleasedThisFrame(kb, Key.Numpad4);
                case Key.Digit5: return ControlReleasedThisFrame(kb, Key.Numpad5);
                case Key.Digit6: return ControlReleasedThisFrame(kb, Key.Numpad6);
                case Key.Digit7: return ControlReleasedThisFrame(kb, Key.Numpad7);
                case Key.Digit8: return ControlReleasedThisFrame(kb, Key.Numpad8);
                case Key.Digit9: return ControlReleasedThisFrame(kb, Key.Numpad9);
                case Key.Digit0: return ControlReleasedThisFrame(kb, Key.Numpad0);
                case Key.LeftShift: return ControlReleasedThisFrame(kb, Key.RightShift);
                case Key.RightShift: return ControlReleasedThisFrame(kb, Key.LeftShift);
                case Key.LeftCtrl: return ControlReleasedThisFrame(kb, Key.RightCtrl);
                case Key.RightCtrl: return ControlReleasedThisFrame(kb, Key.LeftCtrl);
                case Key.LeftAlt: return ControlReleasedThisFrame(kb, Key.RightAlt);
                case Key.RightAlt: return ControlReleasedThisFrame(kb, Key.LeftAlt);
                case Key.Enter: return ControlReleasedThisFrame(kb, Key.NumpadEnter);
                case Key.NumpadEnter: return ControlReleasedThisFrame(kb, Key.Enter);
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
            if (key == Key.None) return false;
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

        private static bool ControlReleasedThisFrame(Keyboard kb, Key key)
        {
            if (key == Key.None) return false;
            try
            {
                var c = kb[key];
                return c != null && c.wasReleasedThisFrame;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private static bool ControlHeld(Keyboard kb, Key key)
        {
            if (key == Key.None) return false;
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
