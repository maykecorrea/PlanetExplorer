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
        public const float PitchDegreesPerPixel = 0.14f;
        /// <summary>Pitch mínimo: liberdade total até a linha do horizonte e leve inclinação para olhar o céu/chefes altos.</summary>
        public const float MinPitchDegrees = -12f;
        /// <summary>Pitch máximo: visão tática quase vertical de cima para baixo (sem inverter o eixo em 90°).</summary>
        public const float MaxPitchDegrees = 85f;
        /// <summary>Distância mínima de zoom in livre (close no herói / sobre o ombro).</summary>
        public const float MinFreeZoomDistance = 1.6f;
        /// <summary>Distância máxima de zoom out livre (visão panorâmica ampla do mapa).</summary>
        public const float MaxFreeZoomDistance = 85f;
        /// <summary>Taxa do amortecimento exponencial (independente do FPS) da órbita.</summary>
        public const float DampingRate = 14f;
        /// <summary>Multiplicador do zoom (rolagem/analógico).</summary>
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

        /// <summary>Zoom livre: distância − delta·14, limitada em [min, max].</summary>
        public static float ApplyZoom(float distance, float zoomDelta, float minDistance, float maxDistance) =>
            Mathf.Clamp(distance - zoomDelta * ZoomUnitsPerDelta, minDistance, maxDistance);
    }

    /// <summary>
    /// Modo de câmera de exploração e combate:
    /// - <see cref="FluidAutoFollow"/>: câmera fluida automática com enquadramento ideal atrás do personagem e rotação automática suave acompanhando o movimento/combate.
    /// - <see cref="FreeManual"/>: câmera livre 360° controlada manualmente pelo jogador (mouse / Q-E / analógico direito).
    /// </summary>
    public enum CameraFollowMode
    {
        FluidAutoFollow = 0,
        FreeManual = 1
    }

    /// <summary>
    /// Regras puras e estáveis da Câmera Fluida Automática (Task #12):
    /// - Respeita ajustes manuais recentes (carência de 1,45s após girar com mouse/Q/E/analógico);
    /// - Quando o jogador caminha/corre/vira ou trava um alvo em combate, desliza suavemente o yaw para trás do herói
    ///   e o pitch para a angulação cinematográfica ideal (~24°);
    /// - Evita giro brusco de 180° quando o jogador recua de costas direto para a câmera.
    /// </summary>
    public static class CameraAutoFollowRules
    {
        public const float ManualOverrideGraceSeconds = 1.45f;
        public const float IdealPitchDegrees = 24f;
        public const float YawAlignSpeedMove = 3.2f;
        public const float YawAlignSpeedCombat = 2.4f;
        public const float PitchAlignSpeed = 2.2f;

        public static void StepFluidFollow(
            CameraFollowMode mode,
            float dt,
            bool manualOrbitThisFrame,
            bool heroMoving,
            bool inCombat,
            Vector3 heroForwardFlat,
            Vector3 moveDirectionFlat,
            ref float manualGraceTimer,
            ref float targetYawDegrees,
            ref float targetPitchDegrees,
            float idealPitchDegrees = IdealPitchDegrees)
        {
            if (dt <= 0f) return;

            if (manualOrbitThisFrame)
            {
                manualGraceTimer = ManualOverrideGraceSeconds;
                return;
            }

            if (mode != CameraFollowMode.FluidAutoFollow)
                return;

            if (manualGraceTimer > 0f)
            {
                manualGraceTimer = Mathf.Max(0f, manualGraceTimer - dt);
                return;
            }

            if (!heroMoving && !inCombat)
                return;

            Vector3 dir = moveDirectionFlat.sqrMagnitude > 0.01f ? moveDirectionFlat.normalized
                : (heroForwardFlat.sqrMagnitude > 0.01f ? heroForwardFlat.normalized : Vector3.zero);
            if (dir.sqrMagnitude < 0.001f)
                return;

            float desiredYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float yawDiff = Mathf.DeltaAngle(targetYawDegrees, desiredYaw);

            // Se estiver andando quase reto para trás (em direção à câmera, > 142°), não gira bruscamente 180°.
            if (heroMoving && !inCombat && Mathf.Abs(yawDiff) > 142f)
                return;

            // Escala o alinhamento com suavidade proporcional ao desvio lateral
            float speed = heroMoving ? YawAlignSpeedMove : YawAlignSpeedCombat;
            float blendYaw = 1f - Mathf.Exp(-speed * dt);
            targetYawDegrees += yawDiff * blendYaw;

            float blendPitch = 1f - Mathf.Exp(-PitchAlignSpeed * dt);
            targetPitchDegrees = Mathf.Lerp(targetPitchDegrees, idealPitchDegrees, blendPitch);
        }
    }

    /// <summary>
    /// Gesto do mouse que separa "clique direito" de "arrastar para girar a câmera", além de suportar
    /// Botão do Meio (arrastar) e Ctrl + mexer o mouse. Puro e testável em EditMode.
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
            /// <summary>Há órbita em andamento (arrasto direito, botão do meio ou Ctrl).</summary>
            public bool Orbiting;
        }

        private bool _owned;        // o aperto direito começou no mundo (não na UI / modal)
        private bool _dragging;     // passou do limiar: virou órbita
        private float _travel;
        private float _pressTime;
        private bool _ctrlOrbit;
        private bool _middleOrbit;

        public bool IsOrbiting => _dragging || _ctrlOrbit || _middleOrbit;

        public Result Update(float now, bool rightPressed, bool rightHeld, bool rightReleased,
            bool ctrlHeld, Vector2 delta, bool worldBlocked, bool modalOpen, bool middleHeld = false)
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

            if (!middleHeld) _middleOrbit = false;
            else if (!_middleOrbit && !worldBlocked) _middleOrbit = true;

            if (rightDragFrame || _ctrlOrbit || _middleOrbit) r.OrbitDelta = delta;
            r.Orbiting = _dragging || _ctrlOrbit || _middleOrbit || rightDragFrame;
            return r;
        }

        public void Reset()
        {
            _owned = false;
            _dragging = false;
            _ctrlOrbit = false;
            _middleOrbit = false;
            _travel = 0f;
        }
    }

    /// <summary>
    /// Ponte com o Input System (activeInputHandler = 1): lê o mouse uma vez por frame (idempotente) e entrega
    /// o delta da órbita (Botão Direito arrastando, Botão do Meio arrastando ou Ctrl + mouse) e o clique direito curto.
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
            bool middle = mouse.middleButton.isPressed;
            _result = State.Update(
                Time.unscaledTime,
                mouse.rightButton.wasPressedThisFrame,
                mouse.rightButton.isPressed,
                mouse.rightButton.wasReleasedThisFrame,
                ctrl,
                mouse.delta.ReadValue(),
                UIInputBlocker.IsWorldPointerBlocked,
                // Modal duro, menu "mole" (não pausa o mundo, t536u) ou janela de engolir clique da UI: cancela o gesto.
                UIInputBlocker.IsModalOpen || UIInputBlocker.AreConfirmKeysBlocked,
                middleHeld: middle);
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
