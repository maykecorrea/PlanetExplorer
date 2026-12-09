using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Regras puras da órbita livre da câmera de jogo (t532u): yaw 360° sem trava, pitch dentro de uma faixa segura
    /// e zoom IDÊNTICO ao de sempre (mesma fórmula, mesmos limites 12–40 m do KharDunSceneRuntimeController).
    /// </summary>
    public static class CameraOrbitRules
    {
        /// <summary>Graus de yaw por pixel de mouse (suave: ~2000 px ≈ uma volta).</summary>
        public const float YawDegreesPerPixel = 0.18f;
        /// <summary>Graus de pitch por pixel (arrastar para cima baixa a câmera, igual ao rig HD-2D).</summary>
        public const float PitchDegreesPerPixel = 0.12f;
        /// <summary>Pitch mínimo: a câmera nunca desce até o chão nem mostra o vazio além do cenário.</summary>
        public const float MinPitchDegrees = 24f;
        /// <summary>Pitch máximo: sempre inclinada, nunca vira vista de cima nem de cabeça para baixo.</summary>
        public const float MaxPitchDegrees = 62f;
        /// <summary>Taxa do amortecimento exponencial (independente do FPS) da órbita.</summary>
        public const float DampingRate = 14f;
        /// <summary>Multiplicador do zoom (rolagem/analógico) — o mesmo valor de antes da órbita livre.</summary>
        public const float ZoomUnitsPerDelta = 14f;

        public static float ClampPitch(float pitchDegrees) =>
            Mathf.Clamp(pitchDegrees, MinPitchDegrees, MaxPitchDegrees);

        /// <summary>Yaw acumulado sem clamp: qualquer valor é válido (volta completa livre).</summary>
        public static float ApplyYaw(float yawDegrees, float deltaPixelsX) =>
            yawDegrees + deltaPixelsX * YawDegreesPerPixel;

        public static float ApplyPitch(float pitchDegrees, float deltaPixelsY) =>
            ClampPitch(pitchDegrees - deltaPixelsY * PitchDegreesPerPixel);

        /// <summary>Aplica delta vertical do mouse em faixa de pitch customizada (Nave-Mãe, Vael-Mora, Sonho, Mapa Estelar, Combate Orbital).</summary>
        public static float ApplyPitch(float pitchDegrees, float deltaPixelsY, float minPitchDegrees, float maxPitchDegrees) =>
            Mathf.Clamp(pitchDegrees - deltaPixelsY * PitchDegreesPerPixel, minPitchDegrees, maxPitchDegrees);

        /// <summary>Fator de suavização 0..1 estável em qualquer FPS (1 − e^(−k·dt)).</summary>
        public static float DampingFactor(float dt) => 1f - Mathf.Exp(-DampingRate * Mathf.Max(0f, dt));

        /// <summary>Zoom inalterado: distância − delta·14, limitada em [min, max].</summary>
        public static float ApplyZoom(float distance, float zoomDelta, float minDistance, float maxDistance) =>
            Mathf.Clamp(distance - zoomDelta * ZoomUnitsPerDelta, minDistance, maxDistance);
    }

    /// <summary>
    /// Gesto do mouse que separa "clique direito" de "arrastar para girar a câmera" e também liga a órbita com Ctrl
    /// (segurar Ctrl e mexer o mouse, sem botão). Puro e testável em EditMode: o chamador passa tempo, botões e delta.
    /// Clique = soltar com menos de <see cref="ClickMaxPixels"/> px de deslocamento em até <see cref="ClickMaxSeconds"/> s.
    /// O clique só é entregue AO SOLTAR, então arrastar nunca dispara skill/ação de clique direito do mundo.
    /// </summary>
    public sealed class CameraOrbitGestureState
    {
        public const float ClickMaxPixels = 6f;
        public const float ClickMaxSeconds = 0.25f;
        /// <summary>Movimento mínimo (px no frame) para o Ctrl começar a girar (ignora tremor de 1 px).</summary>
        public const float CtrlStartPixels = 0.5f;

        public struct Result
        {
            /// <summary>Delta do mouse (px) a aplicar na órbita neste frame.</summary>
            public Vector2 OrbitDelta;
            /// <summary>Clique direito curto concluído neste frame (soltou sem arrastar).</summary>
            public bool RightClick;
            /// <summary>Há órbita em andamento (arrasto direito ou Ctrl).</summary>
            public bool Orbiting;
        }

        private bool _owned;      // o aperto começou no mundo (não na UI / modal)
        private bool _dragging;   // passou do limiar: virou órbita
        private float _travel;
        private float _pressTime;
        private bool _ctrlOrbit;

        public bool IsOrbiting => _dragging || _ctrlOrbit;

        public Result Update(float now, bool rightPressed, bool rightHeld, bool rightReleased,
            bool ctrlHeld, Vector2 delta, bool worldBlocked, bool modalOpen)
        {
            var r = new Result();
            if (modalOpen)
            {
                Reset();
                return r;
            }

            if (rightPressed)
            {
                _owned = !worldBlocked;
                _dragging = false;
                _travel = 0f;
                _pressTime = now;
            }

            bool rightDragFrame = false;
            if (_owned)
            {
                if (rightHeld || rightReleased)
                {
                    _travel += delta.magnitude;
                    if (!_dragging && _travel >= ClickMaxPixels) _dragging = true;
                    rightDragFrame = _dragging;
                }
                else
                {
                    // Perdeu o evento de soltar (foco, frame pulado): encerra sem clique.
                    _owned = false;
                    _dragging = false;
                }

                if (_owned && rightReleased)
                {
                    if (!_dragging && now - _pressTime <= ClickMaxSeconds)
                        r.RightClick = true;
                    _owned = false;
                    _dragging = false;
                }
            }

            if (!ctrlHeld) _ctrlOrbit = false;
            else if (!_ctrlOrbit && !worldBlocked && delta.magnitude >= CtrlStartPixels) _ctrlOrbit = true;

            if (rightDragFrame || _ctrlOrbit) r.OrbitDelta = delta;
            r.Orbiting = _dragging || _ctrlOrbit || rightDragFrame;
            return r;
        }

        public void Reset()
        {
            _owned = false;
            _dragging = false;
            _ctrlOrbit = false;
            _travel = 0f;
        }
    }

    /// <summary>
    /// Ponte com o Input System (activeInputHandler = 1): lê o mouse uma vez por frame (idempotente) e entrega
    /// o delta da órbita e o clique direito curto. Substitui o "botão direito apertou" do mundo (Skill 2), que
    /// agora dispara ao soltar sem arrasto.
    /// </summary>
    public static class CameraOrbitInput
    {
        private static readonly CameraOrbitGestureState State = new CameraOrbitGestureState();
        private static int _frame = int.MinValue;
        private static CameraOrbitGestureState.Result _result;

        public static bool IsOrbiting => State.IsOrbiting;

        /// <summary>Resultado do frame atual (calculado uma vez, seguro chamar de vários sistemas).</summary>
        public static CameraOrbitGestureState.Result Poll()
        {
            if (_frame == Time.frameCount) return _result;
            _frame = Time.frameCount;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null)
            {
                State.Reset();
                _result = default;
                return _result;
            }
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
            _result = State.Update(
                Time.unscaledTime,
                mouse.rightButton.wasPressedThisFrame,
                mouse.rightButton.isPressed,
                mouse.rightButton.wasReleasedThisFrame,
                ctrl,
                mouse.delta.ReadValue(),
                UIInputBlocker.IsWorldPointerBlocked,
                // Modal duro, menu "mole" (não pausa o mundo, t536u) ou janela de engolir clique da UI: cancela o gesto.
                UIInputBlocker.IsModalOpen || UIInputBlocker.AreConfirmKeysBlocked);
            return _result;
        }

        /// <summary>Clique direito curto no mundo (soltou sem arrastar, fora da UI e de modais).</summary>
        public static bool WorldRightClickThisFrame() => Poll().RightClick;

        /// <summary>Menu aberto com o mundo rodando (t536u): cancela o gesto em curso (sem órbita, sem clique-skill).</summary>
        public static void CancelGesture()
        {
            State.Reset();
            _frame = Time.frameCount;
            _result = default;
        }

        public static void ResetForTests()
        {
            State.Reset();
            _frame = int.MinValue;
            _result = default;
        }
    }
}
