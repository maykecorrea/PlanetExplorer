using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Locomoção direcional sem foot sliding para QUALQUER personagem com HeroAnimationController
    /// (herói, aliados, NPCs andando e monstros bípedes Mixamo):
    /// - direção local (frente / ré / esquerda / direita) pela velocidade REAL relativa ao rosto, com histerese;
    /// - ré e lado tocam os clips de andar para trás / de lado (passada medida em ClipMotionTable) e não o andar
    ///   para frente (moonwalk) nem o idle parado enquanto translada;
    /// - playback = velocidade no chão / velocidade da passada do clip (sem slow-mo abaixo de 0,30x; acima do máximo
    ///   troca para a variante de corrida se ela for medida);
    /// - parado mas girando rápido (FaceTowards / virar para o alvo): passos de lado curtos no sentido do giro
    ///   em vez de girar como pião (os clips de virar 90° têm a rotação gravada no corpo e girariam em dobro).
    /// </summary>
    public partial class HeroAnimationController
    {
        /// <summary>Giro parado acima disso (graus/s) vira passos no lugar.</summary>
        public const float TurnStepMinDegPerSec = 70f;
        /// <summary>Movendo e girando mais rápido que isso = virando para o movimento (não é ré/strafe).</summary>
        public const float TurningIntoMoveDegPerSec = 200f;
        /// <summary>Raio aproximado do pé ao centro ao girar no lugar (fração da altura do quadril).</summary>
        public const float TurnFootRadiusHipFrac = 0.20f;
        /// <summary>Ângulo mínimo entre velocidade e rosto para usar o blend 2D em vez do andar para frente puro.</summary>
        public const float DirectionalBlendMinAngleDeg = 12f;

        public LocalMoveDirection LastLocalMoveDirection { get; private set; }
        public bool IsTurnStepping { get; private set; }
        public float YawRateDegPerSec => _yawRateDegPerSec;
        public bool IsDirectionalReverseFallback { get; private set; }

        private float _lastFacingYawDeg = float.NaN;
        private float _yawRateDegPerSec;

        /// <summary>Só atualiza a taxa de giro (quando outra pose — guarda — está tocando).</summary>
        public void TrackFacingOnly(Vector3 facingForward, float dt)
        {
            facingForward.y = 0f;
            if (facingForward.sqrMagnitude < 1e-6f || dt <= 0f) return;
            float yaw = Mathf.Atan2(facingForward.x, facingForward.z) * Mathf.Rad2Deg;
            if (!float.IsNaN(_lastFacingYawDeg))
                _yawRateDegPerSec = Mathf.Lerp(_yawRateDegPerSec, Mathf.DeltaAngle(_lastFacingYawDeg, yaw) / dt, Mathf.Clamp01(dt * 12f));
            _lastFacingYawDeg = yaw;
        }

        /// <summary>
        /// Dirige a locomoção pela velocidade no mundo + direção do rosto. Frente/parado continua no caminho
        /// clássico (SetExplorationLocomotion com gait por velocidade); ré, lado e giro parado usam os clips
        /// direcionais com passada casada.
        /// </summary>
        public void SetDirectionalLocomotion(Vector3 worldVelocity, Vector3 facingForward, float groundY, float dt, float maxRunSpeed = 9.5f, bool isSprinting = false, bool yawAlreadyTracked = false)
        {
            if (IsDead) return;
            _lastLocomotionFrame = Time.frameCount;
            _pendingReturnToIdleAfterOverride = false;
            float stepDt = dt > 0f ? dt : Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
            if (float.IsNaN(stepDt) || float.IsInfinity(stepDt) || stepDt < 0f) stepDt = 0f;
            float vx = worldVelocity.x, vz = worldVelocity.z;
            float speed = Mathf.Sqrt(vx * vx + vz * vz);
            facingForward.y = 0f;
            if (facingForward.sqrMagnitude < 1e-6f) facingForward = transform.forward;

            if (!yawAlreadyTracked) TrackFacingOnly(facingForward, stepDt);

            var dir = LocomotionGaitRules.Classify(vx, vz, facingForward.x, facingForward.z, LastLocalMoveDirection);
            LastLocalMoveDirection = dir;
            // Girando rápido PARA a direção do movimento (herói começando a andar para trás de si): é a virada,
            // não um passo de ré/lado — mantém o caminho frontal para não piscar o clip de ré por 0,2 s.
            if ((dir == LocalMoveDirection.Backward || dir == LocalMoveDirection.Left || dir == LocalMoveDirection.Right) &&
                Mathf.Abs(_yawRateDegPerSec) > TurningIntoMoveDegPerSec)
                dir = LocalMoveDirection.Forward;
            bool turning = dir == LocalMoveDirection.Idle && Mathf.Abs(_yawRateDegPerSec) > TurnStepMinDegPerSec;
            IsTurnStepping = turning;
            IsDirectionalReverseFallback = false;

            // Giro parado: a pose parada continua (idle/guarda) e os PÉS ficam presos no chão; HumanoidFootPlanting
            // dá os passos (um pé de cada vez) quando a torção passa do limite — nada de clip de lado deslizando.
            if (turning)
            {
                if (IsCyclicGaitState(CurrentState)) SetExplorationLocomotion(0f, false, groundY, stepDt, 0f);
                return;
            }

            // Fora do eixo da frente e na faixa do andar: blend direcional 2D (F/B/L/R misturados na mesma fase)
            if (speed > 0.22f && _actionOverrideTimer <= 0f)
            {
                Vector3 fwd = new Vector3(facingForward.x, 0f, facingForward.z).normalized;
                Vector2 local = new Vector2(vx * fwd.z - vz * fwd.x, vx * fwd.x + vz * fwd.z) / speed;
                bool offAxis = Vector2.Angle(local, Vector2.up) > DirectionalBlendMinAngleDeg;
                if (offAxis && Mathf.Abs(_yawRateDegPerSec) <= TurningIntoMoveDegPerSec && TryEnterDirectionalBlend(local, speed, stepDt))
                {
                    if (IsInCombatStance) IsInCombatStance = false;
                    return;
                }
            }

            if (!turning && (dir == LocalMoveDirection.Idle || dir == LocalMoveDirection.Forward))
            {
                float normalized = maxRunSpeed > 0.01f ? Mathf.Clamp01(speed / maxRunSpeed) : 0f;
                SetExplorationLocomotion(normalized, isSprinting, groundY, stepDt, speed);
                return;
            }

            if (_actionOverrideTimer > 0f)
            {
                TickActionOverrideIfNotTickedThisFrame(stepDt);
                if (_actionOverrideTimer > 0f) return;
            }
            if (IsInCombatStance) IsInCombatStance = false;
            LastGroundSpeed = speed;

            HeroMotionState next;
            float groundSpeed = speed;
            if (turning)
            {
                // Unity: yaw crescente = girando para a direita
                next = _yawRateDegPerSec > 0f ? HeroMotionState.WalkStrafeRight : HeroMotionState.WalkStrafeLeft;
                groundSpeed = Mathf.Abs(_yawRateDegPerSec) * Mathf.Deg2Rad * TurnFootRadiusHipFrac * CharacterHipsHeightMeters;
            }
            else
            {
                next = dir == LocalMoveDirection.Backward ? HeroMotionState.WalkBackward
                    : dir == LocalMoveDirection.Left ? HeroMotionState.WalkStrafeLeft : HeroMotionState.WalkStrafeRight;
                float walkV = GetStateGroundSpeedAtUnitPlayback(next);
                if (walkV > 0f && groundSpeed > LocomotionGaitRules.MaxSlideFreeSpeed(walkV))
                {
                    var run = dir == LocalMoveDirection.Backward ? HeroMotionState.RunBackward
                        : dir == LocalMoveDirection.Left ? HeroMotionState.StrafeLeft : HeroMotionState.StrafeRight;
                    float runV = GetStateGroundSpeedAtUnitPlayback(run);
                    if (runV > walkV) next = run;
                }
            }

            bool reverse = false;
            if (!_loadedClips.TryGetValue(next, out var clip) || clip == null || clip.length <= 0.05f)
            {
                // Sem clip direcional: andar para frente TOCADO AO CONTRÁRIO (ré) com passada casada — nunca idle deslizando
                next = HeroMotionState.HeroWalk1;
                reverse = dir == LocalMoveDirection.Backward;
                IsDirectionalReverseFallback = reverse;
            }

            if (next != CurrentState)
            {
                HeroMotionState prev = CurrentState;
                CurrentState = next;
                PlayClipForCurrentState(instant: false, previousState: prev, startNormalizedTime: ComputeGaitSyncStartTime(prev, next));
            }

            float clipV = GetStateGroundSpeedAtUnitPlayback(next);
            float pb = clipV > 0f ? LocomotionGaitRules.StrideMatchedPlayback(groundSpeed, clipV) : Mathf.Clamp(groundSpeed / 1.2f, 0.5f, 1.6f);
            if (float.IsNaN(pb) || float.IsInfinity(pb)) pb = 1f;
            pb = Mathf.Clamp(pb, 0.25f, 2.5f);
            CurrentPlaybackSpeed = pb;
            if (_graphInitialized && _mixer.IsValid())
            {
                var ap = ActivePlayable;
                if (ap.IsValid()) ap.SetSpeed(reverse ? -pb : pb);
            }
        }
    }
}
