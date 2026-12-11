using System;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>Parâmetros iniciais da locomoção aquática (Pass 2).</summary>
    public static class Aquatic2DParams
    {
        public const float Accel = 22f;
        public const float MaxSpeed = 3.75f;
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

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Ciclo procedural de nado (crawl): direções-alvo dos membros no referencial do CORPO
    /// (X = direita do corpo, Y = cabeça/eixo da coluna, Z = frente do peito). Braços em oposição de fase (180°),
    /// pernas em batida curta (flutter) no dobro da frequência. Intensidade 0 = flutuando parado (palmateio), 1 = nado pleno.
    /// </summary>
    public static class SwimStrokeCycle
    {
        public const float IdleCyclesPerSecond = 0.35f, FullCyclesPerSecond = 1.05f;
        public const float LegKickRatio = 2f, LegKickAmplitude = 0.30f;

        public static float CyclesPerSecond(float intensity01) => IdleCyclesPerSecond + (FullCyclesPerSecond - IdleCyclesPerSecond) * Clamp01(intensity01);

        /// <summary>Direção do braço (ombro → cotovelo). side = −1 esquerdo, +1 direito. phase em ciclos (0..1 = 1 braçada).</summary>
        public static VmVec3 ArmDirection(float phase, int side, float intensity01)
        {
            float t = (float)(2.0 * Math.PI * (phase + (side > 0 ? 0.5f : 0f)));
            float s = (float)Math.Sin(t), c = (float)Math.Cos(t);
            // crawl: estende acima da cabeça (+Y), puxa por baixo do peito (+Z), sai pelo quadril (−Y) e recupera por fora/atrás
            var crawl = new VmVec3(side * (0.12f + 0.55f * Math.Max(0f, -s)), c, s);
            // palmateio parado: braços abertos para o lado, varrendo à frente/atrás
            var tread = new VmVec3(side * 0.85f, -0.25f, 0.45f * s);
            return Normalize(Lerp(tread, crawl, Clamp01(intensity01)));
        }

        /// <summary>Direção da coxa (quadril → joelho): batida de pernas alternada.</summary>
        public static VmVec3 LegDirection(float phase, int side, float intensity01)
        {
            float t = (float)(2.0 * Math.PI * (phase * LegKickRatio + (side > 0 ? 0.5f : 0f)));
            float amp = LegKickAmplitude * (0.35f + 0.65f * Clamp01(intensity01));
            return Normalize(new VmVec3(side * 0.10f, -1f, amp * (float)Math.Sin(t)));
        }

        /// <summary>Inclinação do corpo (graus, em torno do eixo lateral): alinha a coluna ao vetor de nado; parado fica quase em pé.</summary>
        public static float BodyPitchDegrees(float velX, float velY, float maxSpeed)
        {
            float speed = (float)Math.Sqrt(velX * velX + velY * velY);
            float k = Clamp01(speed / Math.Max(0.01f, maxSpeed));
            if (speed < 1e-3f) return 12f * k;
            float fromUp = (float)(Math.Atan2(Math.Abs(velX), velY) * 180.0 / Math.PI); // 0 = subindo, 90 = horizontal, 180 = descendo
            return 12f + (Math.Min(fromUp, 150f) - 12f) * k;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static VmVec3 Lerp(VmVec3 a, VmVec3 b, float t) => new VmVec3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
        private static VmVec3 Normalize(VmVec3 v) { float m = (float)Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z); return m < 1e-6f ? new VmVec3(0f, 1f, 0f) : new VmVec3(v.X / m, v.Y / m, v.Z / m); }
    }
}
