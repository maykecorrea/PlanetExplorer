using UnityEngine;

namespace PlanetDiscover.Presentation.Vfx
{
    public enum TransporterBeamMode
    {
        /// <summary>O corpo se desfaz em partículas de energia (saída).</summary>
        Dematerialize = 0,
        /// <summary>As partículas convergem e o corpo se recompõe (chegada).</summary>
        Materialize = 1
    }

    /// <summary>Estado instantâneo do teletransporte (tudo 0..1).</summary>
    public readonly struct TransporterBeamFrame
    {
        public readonly float Dissolve;     // 0 = corpo inteiro, 1 = corpo totalmente desmaterializado
        public readonly float Shimmer;      // cintilação/fresnel de energia no corpo
        public readonly float Emission01;   // taxa relativa de partículas
        public readonly float Light01;      // luz pontual pulsante
        public readonly float Ground01;     // brilho radial no chão
        public readonly float SweepFront01; // altura (0 = pés, 1 = topo) da frente de dissolução

        public TransporterBeamFrame(float dissolve, float shimmer, float emission01, float light01, float ground01, float sweepFront01)
        {
            Dissolve = dissolve;
            Shimmer = shimmer;
            Emission01 = emission01;
            Light01 = light01;
            Ground01 = ground01;
            SweepFront01 = sweepFront01;
        }
    }

    /// <summary>
    /// Linha do tempo pura (sem estado/alocação) do teletransporte estilo Star Trek. Testável em EditMode.
    /// Desmaterializar: 0–18% carga (cintilação + luz), 18–86% o corpo se dissolve em energia (de cima para baixo,
    /// com ruído espalhado), 86–100% as partículas se dissipam. Materializar é o espelho exato no tempo.
    /// </summary>
    public static class TransporterBeamTimeline
    {
        public const float DefaultDuration = 2.2f;
        public const float MinDuration = 0.6f;
        public const float MaxDuration = 6f;
        public const float ChargeEnd = 0.18f;
        public const float DissolveEnd = 0.86f;
        public const int MaxMotesPerFrame = 160;

        public static float ClampDuration(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return DefaultDuration;
            return Mathf.Clamp(seconds, MinDuration, MaxDuration);
        }

        public static float Progress(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || elapsed <= 0f) return 0f;
            return Mathf.Clamp01(elapsed / ClampDuration(duration));
        }

        public static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static float Ramp(float x, float a, float b) => SmoothStep01((x - a) / (b - a));

        public static TransporterBeamFrame Evaluate(TransporterBeamMode mode, float t01)
        {
            float t = float.IsNaN(t01) ? 0f : Mathf.Clamp01(t01);
            // s = tempo "de saída": materializar percorre a mesma curva ao contrário.
            float s = mode == TransporterBeamMode.Dematerialize ? t : 1f - t;

            float dissolve = s <= ChargeEnd ? 0f : (s >= DissolveEnd ? 1f : SmoothStep01((s - ChargeEnd) / (DissolveEnd - ChargeEnd)));
            float shimmer = Ramp(s, 0f, ChargeEnd) * (1f - Ramp(s, 0.90f, 1f));
            float emission = Ramp(s, 0.04f, 0.30f) * (1f - Ramp(s, 0.80f, 1f));
            float light = Ramp(s, 0f, 0.22f) * (1f - Ramp(s, 0.84f, 1f));
            float ground = Ramp(s, 0f, 0.25f) * (1f - Ramp(s, 0.80f, 1f));

            if (mode == TransporterBeamMode.Materialize)
            {
                // Clarão de chegada quando o corpo termina de se recompor.
                float flash = Ramp(t, 0.78f, 0.88f) * (1f - Ramp(t, 0.88f, 1f));
                light = Mathf.Max(light, flash);
                shimmer = Mathf.Max(shimmer, flash * 0.85f);
            }

            return new TransporterBeamFrame(dissolve, shimmer, emission, light, ground, 1f - dissolve);
        }

        /// <summary>Quantas partículas emitir neste frame, com acumulador fracionário (sem alocação) e teto por frame.</summary>
        public static int MotesToEmit(float ratePerSecond, float dt, ref float carry, int cap = MaxMotesPerFrame)
        {
            if (ratePerSecond <= 0f || dt <= 0f || float.IsNaN(ratePerSecond) || float.IsNaN(dt))
            {
                carry = 0f;
                return 0;
            }
            carry += ratePerSecond * dt;
            int n = (int)carry;
            carry -= n;
            if (n > cap)
            {
                n = cap;
                carry = 0f;
            }
            return n;
        }

        /// <summary>
        /// Perfil de raio (0..1 do meio-diâmetro) de uma silhueta humanoide pela altura normalizada — usado quando a
        /// malha não é legível para amostrar pontos: pernas, quadril, tronco, ombros, pescoço e cabeça (nunca um cilindro).
        /// </summary>
        public static float SilhouetteRadius01(float h01)
        {
            float h = Mathf.Clamp01(h01);
            if (h < 0.08f) return Mathf.Lerp(0.42f, 0.36f, h / 0.08f);            // pés
            if (h < 0.45f) return Mathf.Lerp(0.36f, 0.52f, (h - 0.08f) / 0.37f);  // pernas → quadril
            if (h < 0.72f) return Mathf.Lerp(0.52f, 0.64f, (h - 0.45f) / 0.27f);  // tronco → ombros
            if (h < 0.80f) return Mathf.Lerp(0.64f, 0.26f, (h - 0.72f) / 0.08f);  // ombros → pescoço
            if (h < 0.92f) return Mathf.Lerp(0.26f, 0.34f, (h - 0.80f) / 0.12f);  // cabeça
            return Mathf.Lerp(0.34f, 0.12f, (h - 0.92f) / 0.08f);                 // topo da cabeça
        }
    }
}
