using System;
using UnityEngine;
using UnityEngine.InputSystem;
using PlanetDiscover.Presentation.Input;

namespace PlanetDiscover.Presentation
{
    public enum ActiveDesktopInputDevice
    {
        KeyboardAndMouse = 0,
        GamepadXbox = 1,
        GamepadPlayStation = 2
    }

    public enum DesktopActionGlyph
    {
        ConfirmOrInteract = 0,
        CancelOrBack = 1,
        PrimaryAttack = 2,
        SkillPrimary = 3,
        UsePotion = 4,
        SprintOrDodge = 5,
        CameraLeft = 6,
        CameraRight = 7,
        QuickSaveMenu = 8,
        CharacterModal = 9,
        DilemmaOption1 = 10,
        DilemmaOption2 = 11
    }

    /// <summary>
    /// Roteador Unificado de Entrada PC Desktop (Teclado + Mouse + Controle Gamepad Xbox / PlayStation / Steam Deck):
    /// - 100% baseado no Unity Input System (`activeInputHandler = 1`, zero chamadas legadas a `UnityEngine.Input`!).
    /// - Somente PC Desktop (SEM adaptações Mobile/Touch).
    /// - Detecta automaticamente o dispositivo ativo (troca suave de prompts Teclado <-> Xbox <-> PlayStation).
    /// - Aplica zona morta radial calibrada (`0.18`) nos analógicos esquerdo/direito + suporte a Vibração (Rumble).
    /// </summary>
    public static class DesktopInputRouter
    {
        public const float StickDeadzone = 0.18f;
        public static ActiveDesktopInputDevice ActiveDevice { get; private set; } = ActiveDesktopInputDevice.KeyboardAndMouse;

        private static float _rumbleEndRealtime;
        private static bool _rumbleActive;

        public static bool IsGamepadConnected => Gamepad.current != null;
        public static bool IsUsingGamepad => ActiveDevice != ActiveDesktopInputDevice.KeyboardAndMouse;
        private static bool CanReadGameplayInput => !GameInputBindings.IsListening && !GameInputBindings.IsTextInputFocused();
        private static bool IsInputSuppressed => !CanReadGameplayInput;

        /// <summary>
        /// Atualiza detecção automática do dispositivo ativo e desliga vibração ao expirar.
        /// Seguro chamar em Update() de qualquer controlador.
        /// </summary>
        public static void PollActiveDeviceAndRumble()
        {
            var gp = Gamepad.current;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (gp != null)
            {
                bool gpUsed =
                    gp.leftStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone ||
                    gp.rightStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone ||
                    gp.dpad.ReadValue().sqrMagnitude > 0.1f ||
                    gp.buttonSouth.wasPressedThisFrame ||
                    gp.buttonEast.wasPressedThisFrame ||
                    gp.buttonWest.wasPressedThisFrame ||
                    gp.buttonNorth.wasPressedThisFrame ||
                    gp.leftShoulder.wasPressedThisFrame ||
                    gp.rightShoulder.wasPressedThisFrame ||
                    gp.leftStickButton.wasPressedThisFrame ||
                    gp.startButton.wasPressedThisFrame ||
                    gp.selectButton.wasPressedThisFrame ||
                    gp.leftTrigger.ReadValue() > 0.35f ||
                    gp.rightTrigger.ReadValue() > 0.35f;

                if (gpUsed)
                    ActiveDevice = DetectGamepadStyle(gp);
            }

            if (kb != null && kb.anyKey.wasPressedThisFrame)
                ActiveDevice = ActiveDesktopInputDevice.KeyboardAndMouse;
            else if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                ActiveDevice = ActiveDesktopInputDevice.KeyboardAndMouse;

            if (_rumbleActive && Time.realtimeSinceStartup >= _rumbleEndRealtime)
            {
                StopRumble();
            }
        }

        public static ActiveDesktopInputDevice DetectGamepadStyle(Gamepad gp)
        {
            if (gp == null) return ActiveDesktopInputDevice.KeyboardAndMouse;
            string desc = ((gp.displayName ?? "") + " " + (gp.name ?? "") + " " + (gp.description.product ?? "")).ToLowerInvariant();
            if (desc.Contains("dualshock") || desc.Contains("dualsense") || desc.Contains("playstation") || desc.Contains("ps4") || desc.Contains("ps5") || desc.Contains("sony"))
                return ActiveDesktopInputDevice.GamepadPlayStation;
            return ActiveDesktopInputDevice.GamepadXbox;
        }

        /// <summary>
        /// Aplica zona morta radial limpa para analógicos (método puro e testável em EditMode!).
        /// </summary>
        public static Vector2 ApplyRadialDeadzone(Vector2 raw, float deadzone = StickDeadzone)
        {
            float mag = raw.magnitude;
            if (mag <= deadzone) return Vector2.zero;
            float scaled = Mathf.Clamp01((mag - deadzone) / Mathf.Max(0.001f, 1f - deadzone));
            return (raw / mag) * scaled;
        }

        /// <summary>
        /// Movimento unificado 2D: WASD / Setas + Analógico Esquerdo.
        /// D-Pad fica reservado às ações rápidas (Cima: IA da party, Baixo: Poção, Direita: Trocar líder) e à navegação direta em menus.
        /// </summary>
        public static Vector2 GetMoveVector()
        {
            PollActiveDeviceAndRumble();
            if (IsInputSuppressed) return Vector2.zero;

            Vector2 move = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (GameInputBindings.IsHeld(GameInputAction.MoveLeft) || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (GameInputBindings.IsHeld(GameInputAction.MoveRight) || kb.rightArrowKey.isPressed) move.x += 1f;
                if (GameInputBindings.IsHeld(GameInputAction.MoveBack) || kb.downArrowKey.isPressed) move.y -= 1f;
                if (GameInputBindings.IsHeld(GameInputAction.MoveForward) || kb.upArrowKey.isPressed) move.y += 1f;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 stick = ApplyRadialDeadzone(gp.leftStick.ReadValue());
                if (stick.sqrMagnitude > move.sqrMagnitude) move = stick;
            }

            if (move.sqrMagnitude > 1f) move.Normalize();
            return move;
        }

        /// <summary>
        /// Analógico Direito para câmera suave / zoom no Gamepad.
        /// </summary>
        public static Vector2 GetRightStickVector()
        {
            if (IsInputSuppressed) return Vector2.zero;
            var gp = Gamepad.current;
            if (gp == null) return Vector2.zero;
            return ApplyRadialDeadzone(gp.rightStick.ReadValue(), 0.22f);
        }

        /// <summary>
        /// Zoom de câmera unificado: Roda do Mouse + Analógico Direito Y.
        /// </summary>
        public static float GetCameraZoomDelta(float dt)
        {
            float delta = 0f;
            var mouse = Mouse.current;
            if (mouse != null && !KharDunHudMinimap.PointerCapturesScroll) // mapa de área aberto sob o mouse: a roda dá zoom no mapa
                delta += mouse.scroll.ReadValue().y * 0.015f;

            Vector2 rs = GetRightStickVector();
            if (Mathf.Abs(rs.y) > 0.01f)
                delta += rs.y * 1.4f * dt;

            return delta;
        }

        public static bool IsSprintHeld()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.IsHeld(GameInputAction.Sprint))
                return true;

            var kb = Keyboard.current;
            if (kb != null && kb.rightShiftKey.isPressed && GameInputBindings.GetKey(GameInputAction.Sprint) == Key.LeftShift)
                return true;

            var gp = Gamepad.current;
            if (gp != null && gp.rightTrigger.ReadValue() > 0.35f)
                return true;

            return false;
        }

        public static bool WasCameraRotateLeftPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.CameraLeft)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.leftShoulder.wasPressedThisFrame;
        }

        public static bool WasCameraRotateRightPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.CameraRight)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.rightShoulder.wasPressedThisFrame;
        }

        /// <summary>
        /// Troca de personagem controlado na Party (TAB no teclado · D-Pad Direita no Gamepad).
        /// Separado de Select/View (ficha do personagem / inventário) e de D-Pad Cima/Baixo (IA da party / poção).
        /// </summary>
        public static bool WasSwitchPartyLeaderPressed()
        {
            if (IsInputSuppressed) return false;
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.dpad.right.wasPressedThisFrame;
        }

        /// <summary>
        /// Próximo alvo: tecla configurável (padrão Caps Lock) ou Mouse 4 (botão lateral "voltar").
        /// Nunca dispara enquanto um campo de texto tem o foco (Caps Lock só muda maiúsculas ali) nem durante um rebind.
        /// </summary>
        public static bool WasCycleNearestTargetPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.CycleNearestTarget)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.backButton.wasPressedThisFrame;
        }

        public static bool WasInteractOrConfirmPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Interact) || GameInputBindings.WasPressed(GameInputAction.Confirm))
                return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame; // A (Xbox) / X (PlayStation)
        }

        /// <summary>
        /// Pulo: tecla configurável (padrão Espaço) · L3 / LS (clique do analógico esquerdo) no Gamepad.
        /// Exclusivo (removido de Sprint, que fica em RT/R2) para evitar colisão com buttonSouth (Interagir/Confirmar)
        /// e buttonEast (Cancelar/Pular cutscene/Fechar modal/Cancelar conjuração).
        /// </summary>
        public static bool WasJumpPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Jump))
                return true;
            var gp = Gamepad.current;
            return gp != null && gp.leftStickButton.wasPressedThisFrame; // L3 / LS
        }

        /// <summary>
        /// Cancelar/pular cutscene ou diálogo: não usa Start/Options para evitar duplo disparo com QuickSave.
        /// </summary>
        public static bool WasCancelOrSkipPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Cancel)
                || GameInputBindings.WasPressed(GameInputAction.Jump)
                || GameInputBindings.WasPressed(GameInputAction.Attack))
                return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonEast.wasPressedThisFrame; // B / O
        }

        public static bool WasCloseModalPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Cancel)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonEast.wasPressedThisFrame; // B / O
        }

        public static bool WasPrimaryAttackPressed()
        {
            if (GameInputBindings.WasPressed(GameInputAction.Attack)) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
            if (IsInputSuppressed) return false;
            var gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasPressedThisFrame; // X (Xbox) / Quadrado (PS)
        }

        /// <summary>True enquanto a tecla de ataque (se customizada) ou o botão de ataque do controle estiver segurado.</summary>
        public static bool IsPrimaryAttackKeyOrGamepadHeld()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.IsHeld(GameInputAction.Attack)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonWest.isPressed; // X (Xbox) / Quadrado (PS)
        }

        public static bool WasPrimarySkillPressed()
        {
            if (GameInputBindings.WasPressed(GameInputAction.Skill1)) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame) return true;
            if (IsInputSuppressed) return false;
            var gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasPressedThisFrame; // Y (Xbox) / Triangulo (PS)
        }

        public static bool WasUsePotionPressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Potion)) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.dpad.down.wasPressedThisFrame || gp.leftTrigger.wasPressedThisFrame);
        }

        public static bool WasUseManaPotionPressed()
        {
            return GameInputBindings.WasPressed(GameInputAction.ManaPotion);
        }

        public static bool WasQuickSavePressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.QuickSave)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.startButton.wasPressedThisFrame;
        }

        public static bool WasCharacterModalTogglePressed()
        {
            if (IsInputSuppressed) return false;
            if (GameInputBindings.WasPressed(GameInputAction.CharacterSheet) || GameInputBindings.WasPressed(GameInputAction.Inventory)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.selectButton.wasPressedThisFrame;
        }

        public static bool WasTabPrevPressed()
        {
            if (IsInputSuppressed) return false;
            var gp = Gamepad.current;
            return gp != null && gp.leftShoulder.wasPressedThisFrame;
        }

        public static bool WasTabNextPressed()
        {
            if (IsInputSuppressed) return false;
            var gp = Gamepad.current;
            return gp != null && gp.rightShoulder.wasPressedThisFrame;
        }

        public static bool WasDigitPressed(int digit)
        {
            if (digit == 1) return GameInputBindings.WasPressed(GameInputAction.Skill1);
            if (digit == 2) return GameInputBindings.WasPressed(GameInputAction.Skill2);
            if (digit == 3) return GameInputBindings.WasPressed(GameInputAction.Skill3);
            if (digit == 4) return GameInputBindings.WasPressed(GameInputAction.Skill4);
            if (digit == 5) return GameInputBindings.WasPressed(GameInputAction.Skill5);
            return false;
        }

        public static bool WasDilemmaOption1Pressed()
        {
            if (IsInputSuppressed) return false;
            if (WasDigitPressed(1)) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame);
        }

        public static bool WasDilemmaOption2Pressed()
        {
            if (IsInputSuppressed) return false;
            if (WasDigitPressed(2)) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonEast.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame);
        }

        /// <summary>
        /// Dispara vibração tátil no Gamepad (golpe do Boss, STUN, explosão do Bolão de Luz, Crítico!).
        /// </summary>
        public static void TriggerRumble(float lowFrequency, float highFrequency, float durationSeconds = 0.22f)
        {
            if (!GameSettingsManager.GamepadRumbleEnabled) return;
            var gp = Gamepad.current;
            if (gp == null) return;
            gp.SetMotorSpeeds(Mathf.Clamp01(lowFrequency), Mathf.Clamp01(highFrequency));
            _rumbleActive = true;
            _rumbleEndRealtime = Time.realtimeSinceStartup + Mathf.Max(0.05f, durationSeconds);
        }

        public static void StopRumble()
        {
            _rumbleActive = false;
            var gp = Gamepad.current;
            if (gp != null) gp.SetMotorSpeeds(0f, 0f);
        }

        /// <summary>
        /// Retorna o rótulo visual adaptado ao dispositivo ativo (Teclado PC / Xbox / PlayStation).
        /// </summary>
        public static string GetGlyphLabel(DesktopActionGlyph action, ActiveDesktopInputDevice? overrideDevice = null)
        {
            var dev = overrideDevice ?? ActiveDevice;
            bool isPs = dev == ActiveDesktopInputDevice.GamepadPlayStation;
            bool isPad = dev != ActiveDesktopInputDevice.KeyboardAndMouse;

            switch (action)
            {
                case DesktopActionGlyph.ConfirmOrInteract: return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Interact) + " / " + GameInputBindings.KeycapOf(GameInputAction.Confirm) + "]" : (isPs ? "[✕]" : "[A]");
                case DesktopActionGlyph.CancelOrBack:      return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Cancel) + "]" : (isPs ? "[○]" : "[B]");
                case DesktopActionGlyph.PrimaryAttack:
                    if (isPad) return isPs ? "[□]" : "[X]";
                    return GameInputBindings.GetKey(GameInputAction.Attack) == Key.None
                        ? "[Clique / 1–8]"
                        : "[" + GameInputBindings.KeycapOf(GameInputAction.Attack) + " / Clique]";
                case DesktopActionGlyph.SkillPrimary:      return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Skill1) + "–" + GameInputBindings.KeycapOf(GameInputAction.Skill4) + " / Dir.]" : (isPs ? "[△]" : "[Y]");
                case DesktopActionGlyph.UsePotion:         return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Potion) + "]" : (isPs ? "[L2 / ↓]" : "[LT / ↓]");
                case DesktopActionGlyph.SprintOrDodge:     return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.SprintDodge) + "]" : (isPs ? "[R2]" : "[RT]");
                case DesktopActionGlyph.CameraLeft:        return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.CameraLeft) + "]" : (isPs ? "[L1]" : "[LB]");
                case DesktopActionGlyph.CameraRight:       return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.CameraRight) + "]" : (isPs ? "[R1]" : "[RB]");
                case DesktopActionGlyph.QuickSaveMenu:     return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.QuickSave) + "]" : (isPs ? "[OPTIONS]" : "[START]");
                case DesktopActionGlyph.CharacterModal:    return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.CharacterSheet) + " / " + GameInputBindings.KeycapOf(GameInputAction.Inventory) + "]" : (isPs ? "[TOUCH/SHARE]" : "[VIEW]");
                case DesktopActionGlyph.DilemmaOption1:    return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Skill1) + "]" : (isPs ? "[✕ / □]" : "[A / X]");
                case DesktopActionGlyph.DilemmaOption2:    return !isPad ? "[" + GameInputBindings.KeycapOf(GameInputAction.Skill2) + "]" : (isPs ? "[○ / △]" : "[B / Y]");
                default: return "";
            }
        }
    }
}
