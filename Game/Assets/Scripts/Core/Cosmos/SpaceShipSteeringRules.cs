using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regra pura (sem Unity) da direção da nave pelo mouse no Voo Espacial.
    /// O delta do mouse é por frame (pixels/frame): aqui vira velocidade (px/s) dividindo pelo dt, então a resposta
    /// independe do FPS. Curva suave (expoente) dá precisão em movimentos pequenos e limita o máximo; suavização
    /// exponencial independente do FPS tira o tremor.
    /// </summary>
    public static class SpaceShipSteeringRules
    {
        /// <summary>Velocidade do mouse (px/s) que dá deflexão total no multiplicador 1.</summary>
        public const float FullDeflectionPixelsPerSecond = 1500f;
        public const float ResponseExponent = 1.35f;
        public const float SmoothingRate = 14f;
        public const float DefaultSensitivity = 1f;
        public const float MinSensitivity = 0.3f;
        public const float MaxSensitivity = 2.5f;
        public const string SensitivityPrefsKey = "pd_space_mouse_sensitivity";

        public static float ClampSensitivity(float s)
        {
            if (float.IsNaN(s) || float.IsInfinity(s)) return DefaultSensitivity;
            return Math.Max(MinSensitivity, Math.Min(MaxSensitivity, s));
        }

        /// <summary>Deflexão [-1,1] para um delta de mouse (px no frame) e dt (s).</summary>
        public static float Deflection(float mouseDeltaPixels, float dt, float sensitivity)
        {
            if (dt <= 1e-5f) return 0f;
            float rate = mouseDeltaPixels / dt;
            float n = rate * ClampSensitivity(sensitivity) / FullDeflectionPixelsPerSecond;
            float a = Math.Min(1f, Math.Abs(n));
            float curved = (float)Math.Pow(a, ResponseExponent);
            return n < 0f ? -curved : curved;
        }

        /// <summary>Suavização exponencial independente do FPS.</summary>
        public static float Smooth(float current, float target, float dt)
        {
            if (dt <= 0f) return current;
            float k = 1f - (float)Math.Exp(-SmoothingRate * dt);
            return current + (target - current) * k;
        }
    }
}
