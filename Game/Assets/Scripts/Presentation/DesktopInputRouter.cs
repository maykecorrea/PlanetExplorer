using System;
using UnityEngine;
using UnityEngine.InputSystem;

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
        /// Movimento unificado 2D: WASD / Setas + Analógico Esquerdo + D-Pad.
        /// </summary>
        public static Vector2 GetMoveVector()
        {
            PollActiveDeviceAndRumble();
            Vector2 move = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 stick = ApplyRadialDeadzone(gp.leftStick.ReadValue());
                Vector2 dpad = gp.dpad.ReadValue();
                if (stick.sqrMagnitude > move.sqrMagnitude) move = stick;
                if (dpad.sqrMagnitude > move.sqrMagnitude) move = dpad;
            }

            if (move.sqrMagnitude > 1f) move.Normalize();
            return move;
        }

        /// <summary>
        /// Analógico Direito para câmera suave / zoom no Gamepad.
        /// </summary>
        public static Vector2 GetRightStickVector()
        {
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
            if (mouse != null)
                delta += mouse.scroll.ReadValue().y * 0.015f;

            Vector2 rs = GetRightStickVector();
            if (Mathf.Abs(rs.y) > 0.01f)
                delta += rs.y * 1.4f * dt;

            return delta;
        }

        public static bool IsSprintHeld()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                return true;

            var gp = Gamepad.current;
            if (gp != null && (gp.rightTrigger.ReadValue() > 0.35f || gp.leftStickButton.isPressed))
                return true;

            return false;
        }

        public static bool WasCameraRotateLeftPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.qKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.leftShoulder.wasPressedThisFrame;
        }

        public static bool WasCameraRotateRightPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.rightShoulder.wasPressedThisFrame;
        }

        public static bool WasInteractOrConfirmPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame; // A (Xbox) / X (PlayStation)
        }

        public static bool WasCancelOrSkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonEast.wasPressedThisFrame || gp.startButton.wasPressedThisFrame); // B / O ou Start
        }

        public static bool WasCloseModalPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonEast.wasPressedThisFrame; // B / O
        }

        public static bool WasPrimaryAttackPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonWest.wasPressedThisFrame; // X (Xbox) / Quadrado (PS)
        }

        public static bool WasPrimarySkillPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)) return true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.buttonNorth.wasPressedThisFrame; // Y (Xbox) / Triangulo (PS)
        }

        public static bool WasUsePotionPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) return true; // R (1–4 agora são a barra de habilidades no mapa)
            var gp = Gamepad.current;
            return gp != null && (gp.dpad.down.wasPressedThisFrame || gp.leftTrigger.wasPressedThisFrame);
        }

        public static bool WasQuickSavePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f5Key.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            return gp != null && gp.startButton.wasPressedThisFrame;
        }

        public static bool WasCharacterModalTogglePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.cKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)) return true;
            var gp = Gamepad.current;
            return gp != null && gp.selectButton.wasPressedThisFrame;
        }

        public static bool WasTabPrevPressed()
        {
            var gp = Gamepad.current;
            return gp != null && gp.leftShoulder.wasPressedThisFrame;
        }

        public static bool WasTabNextPressed()
        {
            var gp = Gamepad.current;
            return gp != null && gp.rightShoulder.wasPressedThisFrame;
        }

        public static bool WasDigitPressed(int digit1To3)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (digit1To3 == 1) return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
            if (digit1To3 == 2) return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
            if (digit1To3 == 3) return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
            return false;
        }

        public static bool WasDilemmaOption1Pressed()
        {
            if (WasDigitPressed(1)) return true;
            var gp = Gamepad.current;
            return gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.buttonWest.wasPressedThisFrame);
        }

        public static bool WasDilemmaOption2Pressed()
        {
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
                case DesktopActionGlyph.ConfirmOrInteract: return !isPad ? "[F / ENTER]" : (isPs ? "[✕]" : "[A]");
                case DesktopActionGlyph.CancelOrBack:      return !isPad ? "[ESC]" : (isPs ? "[○]" : "[B]");
                case DesktopActionGlyph.PrimaryAttack:     return !isPad ? "[ESPAÇO / Clique]" : (isPs ? "[□]" : "[X]");
                case DesktopActionGlyph.SkillPrimary:      return !isPad ? "[1 / Dir.]" : (isPs ? "[△]" : "[Y]");
                case DesktopActionGlyph.UsePotion:         return !isPad ? "[2]" : (isPs ? "[L2 / ↓]" : "[LT / ↓]");
                case DesktopActionGlyph.SprintOrDodge:     return !isPad ? "[SHIFT]" : (isPs ? "[R2]" : "[RT]");
                case DesktopActionGlyph.CameraLeft:        return !isPad ? "[Q]" : (isPs ? "[L1]" : "[LB]");
                case DesktopActionGlyph.CameraRight:       return !isPad ? "[E]" : (isPs ? "[R1]" : "[RB]");
                case DesktopActionGlyph.QuickSaveMenu:     return !isPad ? "[F5]" : (isPs ? "[OPTIONS]" : "[START]");
                case DesktopActionGlyph.CharacterModal:    return !isPad ? "[C / I]" : (isPs ? "[TOUCH/SHARE]" : "[VIEW]");
                case DesktopActionGlyph.DilemmaOption1:    return !isPad ? "[1]" : (isPs ? "[✕ / □]" : "[A / X]");
                case DesktopActionGlyph.DilemmaOption2:    return !isPad ? "[2]" : (isPs ? "[○ / △]" : "[B / Y]");
                default: return "";
            }
        }
    }
}
