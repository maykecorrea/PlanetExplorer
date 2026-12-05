using System;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>Parâmetros iniciais da locomoção aquática (Pass 2).</summary>
    public static class Aquatic2DParams
    {
        public const float Accel = 22f;
        public const float MaxSpeed = 7.5f;
        public const float ExpDrag = 4.2f;          // ~0,25 s de deslize
        public const float SinkSpeed = -1.2f;       // afundar suave sem input vertical
        public const float SwimImpulse = 6.0f;      // pulo/cima = braçada
        public const float SwimImpulseCooldown = 0.35f;
        public const float YawLerpSeconds = 0.12f;  // giro entre +90° e −90°
        public const float PauseRestoreFraction = 0.30f;
        public const float HeavyHitRecoil = 2.2f;   // golpe pesado empurra o atacante um pouco para trás
        public const float ThermalForce = 30f;      // corrente termal (0, 28–32)
        public const float CurrentSpeedCap = MaxSpeed * 1.4f;
    }

    /// <summary>
    /// Estado de locomoção "Aquatic2D": substitui SÓ o cálculo de velocidade (+ conjunto de animações na apresentação).
    /// Combate, skills, Stagger e Pausa Tática continuam nos sistemas existentes. Plano XY (X = frente/trás, Y = cima/baixo).
    /// Input chega já abstraído (eixos −1..1 vindos do GameInputBindings), nunca lido aqui.
    /// </summary>
    public sealed class Aquatic2DLocomotion
    {
        public float VelX, VelY;
        /// <summary>Yaw visual em graus: +90 = olhando para a direita (frente), −90 = esquerda.</summary>
        public float YawDegrees = 90f;
        public float FacingSign => YawDegrees >= 0f ? 1f : -1f;
        public bool Paused { get; private set; }
        private float _pausedVx, _pausedVy;
        private float _impulseCd;
        private float _targetYaw = 90f;
        /// <summary>Taxa de bolhas sugerida (partículas/s) para a apresentação.</summary>
        public float BubbleRate { get; private set; }
        /// <summary>Incrementa a cada braçada (a apresentação solta um burst de bolhas + som).</summary>
        public int StrokeCount { get; private set; }
        public float SpeedMultiplier = 1f;

        public float Speed => (float)Math.Sqrt(VelX * VelX + VelY * VelY);

        public void Tick(float dt, float inputX, float inputY, bool swimPressed, float currentFx = 0f, float currentFy = 0f)
        {
            if (dt <= 0f || Paused) return;
            inputX = Clamp(inputX, -1f, 1f);
            inputY = Clamp(inputY, -1f, 1f);
            float max = Aquatic2DParams.MaxSpeed * SpeedMultiplier;
            float dragK = 1f - (float)Math.Exp(-Aquatic2DParams.ExpDrag * dt);

            if (Math.Abs(inputX) > 0.05f) VelX += inputX * Aquatic2DParams.Accel * dt;
            else VelX -= VelX * dragK;

            if (Math.Abs(inputY) > 0.05f) VelY += inputY * Aquatic2DParams.Accel * dt;
            else VelY += (Aquatic2DParams.SinkSpeed - VelY) * dragK;

            _impulseCd = Math.Max(0f, _impulseCd - dt);
            if (swimPressed && _impulseCd <= 0f)
            {
                VelY = Math.Max(VelY, 0f) + Aquatic2DParams.SwimImpulse;
                _impulseCd = Aquatic2DParams.SwimImpulseCooldown;
                StrokeCount++;
            }

            // Limite próprio do nado; correntes podem passar dele até o teto de corrente.
            float sp = Speed;
            if (sp > max && currentFx == 0f && currentFy == 0f) { float k = max / sp; VelX *= k; VelY *= k; }
            VelX += currentFx * dt;
            VelY += currentFy * dt;
            float cap = Aquatic2DParams.CurrentSpeedCap * SpeedMultiplier;
            sp = Speed;
            if (sp > cap) { float k = cap / sp; VelX *= k; VelY *= k; }

            if (inputX > 0.05f) _targetYaw = 90f; else if (inputX < -0.05f) _targetYaw = -90f;
            float a = 1f - (float)Math.Exp(-3f * dt / Aquatic2DParams.YawLerpSeconds); // ~95% do giro em 0,12 s
            YawDegrees += (_targetYaw - YawDegrees) * a;

            BubbleRate = 2f + Speed * 3f;
        }

        public void ApplyKnockback(float kx, float ky) { if (!Paused) { VelX += kx; VelY += ky; } }

        /// <summary>Golpe pesado que acertou: recuo aquático leve do atacante (oposto à direção que ele olha).</summary>
        public void OnHeavyHitLanded() => ApplyKnockback(-FacingSign * Aquatic2DParams.HeavyHitRecoil, 0f);

        /// <summary>Pausa Tática: congela a velocidade; ao retomar devolve 30% dela.</summary>
        public void Pause()
        {
            if (Paused) return;
            Paused = true; _pausedVx = VelX; _pausedVy = VelY; VelX = 0f; VelY = 0f;
        }

        public void Resume()
        {
            if (!Paused) return;
            Paused = false;
            VelX = _pausedVx * Aquatic2DParams.PauseRestoreFraction;
            VelY = _pausedVy * Aquatic2DParams.PauseRestoreFraction;
        }

        /// <summary>Colisão resolvida pela apresentação: zera a componente bloqueada.</summary>
        public void OnBlocked(bool blockedX, bool blockedY) { if (blockedX) VelX = 0f; if (blockedY) VelY = 0f; }

        private static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
    }

    /// <summary>Aliados na água: seguem "migalhas" do líder com atraso (~0,4 s / ~0,8 s) e pequeno deslocamento em Z; sem colisão com o jogador.</summary>
    public sealed class AquaticBreadcrumbTrail
    {
        private readonly float[] _t, _x, _y;
        private int _head, _count;
        private float _clock;
        public AquaticBreadcrumbTrail(int capacity = 256) { _t = new float[capacity]; _x = new float[capacity]; _y = new float[capacity]; }

        public void Record(float dt, float x, float y)
        {
            _clock += Math.Max(0f, dt);
            _t[_head] = _clock; _x[_head] = x; _y[_head] = y;
            _head = (_head + 1) % _t.Length;
            _count = Math.Min(_count + 1, _t.Length);
        }

        public bool Sample(float delaySeconds, out float x, out float y)
        {
            x = y = 0f;
            if (_count == 0) return false;
            float target = _clock - delaySeconds;
            int idx = (_head - 1 + _t.Length) % _t.Length;
            for (int i = 0; i < _count; i++)
            {
                int j = (_head - 1 - i + _t.Length * 2) % _t.Length;
                idx = j;
                if (_t[j] <= target) break;
            }
            x = _x[idx]; y = _y[idx];
            return true;
        }
    }
}
