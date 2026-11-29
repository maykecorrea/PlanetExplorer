using System;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Lógica pura (EditMode, sem UnityEngine) dos efeitos da barra líquida:
    /// onda/sloshing, flash e tremer no dano, brilho na cura, pulso com vida baixa.
    /// Compõe com <see cref="DelayedVitalBarModel"/> (rastro atrasado) — não substitui o sistema de HP/MP.
    /// </summary>
    public sealed class LiquidVitalFxModel
    {
        public const float LowThreshold = 0.25f;
        /// <summary>O flash some em no máximo 0,12 s (decae a 1/0,12 por segundo).</summary>
        public const float FlashDurationSeconds = 0.12f;
        public const float FlashDecayPerSecond = 1f / FlashDurationSeconds;
        public const float SloshDecayPerSecond = 1.85f;
        public const float ShakeDecayPerSecond = 9.5f;
        public const float ShimmerDecayPerSecond = 2.2f;
        public const float DamageFlashImpulse = 1f;
        public const float DamageSloshImpulse = 1f;
        public const float DamageShakeImpulse = 1f;
        public const float HealShimmerImpulse = 1f;
        public const float HealSloshImpulse = 0.35f;
        public const float Epsilon = 0.0005f;
        public const float PulseRadiansPerSecond = 5.2f;
        public const float SloshRadiansPerSecond = 8.4f;
        public const float ShakeRadiansPerSecond = 52f;

        public float Flash { get; private set; }
        public float Slosh { get; private set; }
        public float SloshPhase { get; private set; }
        public float Shake { get; private set; }
        public float ShakePhase { get; private set; }
        public float HealShimmer { get; private set; }
        public float LowPulse { get; private set; }
        public float AnimTime { get; private set; }

        private float _lastTarget = 1f;
        private bool _hasLast;

        public void Snap(float value)
        {
            Flash = 0f;
            Slosh = 0f;
            Shake = 0f;
            HealShimmer = 0f;
            LowPulse = 0f;
            _lastTarget = Sanitize01(value);
            _hasLast = true;
        }

        /// <summary>Avança os efeitos a partir da barra de vitais já atualizada (SetTarget neste quadro).</summary>
        public void Step(DelayedVitalBarModel bar, float dt, bool cheap)
        {
            if (bar == null) return;
            Step(bar.Target, bar.Front, bar.HealPreviewActive, dt, cheap);
        }

        public void Step(float target, float front, bool healPreview, float dt, bool cheap)
        {
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            AnimTime += dt;

            target = Sanitize01(target);
            front = Sanitize01(front);

            if (_hasLast)
            {
                float delta = target - _lastTarget;
                if (delta < -Epsilon)
                {
                    float punch = Math.Min(1f, (-delta) * 2.2f);
                    Flash = Math.Min(1f, Flash + DamageFlashImpulse * (0.55f + 0.45f * punch));
                    Slosh = Math.Min(1.6f, Slosh + DamageSloshImpulse * (0.55f + 0.45f * punch));
                    Shake = Math.Min(1f, Shake + DamageShakeImpulse * (0.5f + 0.5f * punch));
                }
                else if (delta > Epsilon)
                {
                    HealShimmer = Math.Min(1f, HealShimmer + HealShimmerImpulse);
                    Slosh = Math.Min(1.1f, Slosh + HealSloshImpulse);
                }
            }
            _lastTarget = target;
            _hasLast = true;

            if (cheap)
            {
                // Modo leve: preenche e o rastro continuam; sem onda, tremer ou bolhas.
                Flash = Decay(Flash, FlashDecayPerSecond * 1.4f, dt);
                HealShimmer = Decay(HealShimmer, ShimmerDecayPerSecond * 1.6f, dt);
                Slosh = 0f;
                Shake = 0f;
                LowPulse = front < LowThreshold ? 0.28f : 0f;
                return;
            }

            Flash = Decay(Flash, FlashDecayPerSecond, dt);
            Slosh = Decay(Slosh, SloshDecayPerSecond, dt);
            Shake = Decay(Shake, ShakeDecayPerSecond, dt);
            HealShimmer = Decay(HealShimmer, ShimmerDecayPerSecond, dt);

            SloshPhase += dt * (SloshRadiansPerSecond + Slosh * 5.5f);
            ShakePhase += dt * ShakeRadiansPerSecond;

            if (front < LowThreshold)
            {
                float tightness = 1f - front / LowThreshold;
                LowPulse = (0.42f + 0.58f * (0.5f + 0.5f * (float)Math.Sin(AnimTime * PulseRadiansPerSecond))) * tightness;
            }
            else
            {
                LowPulse = 0f;
            }
        }

        /// <summary>Deslocamento em pixels da moldura no impacto (0 no modo leve).</summary>
        public void ShakeOffset(float pixels, out float x, out float y)
        {
            if (Shake <= 0.001f || pixels <= 0f)
            {
                x = 0f;
                y = 0f;
                return;
            }
            x = (float)Math.Sin(ShakePhase) * pixels * Shake;
            y = (float)Math.Cos(ShakePhase * 1.37f) * pixels * 0.55f * Shake;
        }

        private static float Decay(float value, float perSecond, float dt)
        {
            if (value <= 0f) return 0f;
            value -= perSecond * dt;
            return value > 0f ? value : 0f;
        }

        private static float Sanitize01(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
