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
        public const float FullDeflectionPixelsPerSecond = 1050f;
        public const float ResponseExponent = 1.12f;
        public const float SmoothingRate = 22f;
        public const float DefaultSensitivity = 1.0f;
        public const float MinSensitivity = 0.3f;
        public const float MaxSensitivity = 3.0f;
        public const string SensitivityPrefsKey = "pd_space_mouse_sensitivity";

        public static float ClampSensitivity(float s)
        {
            if (float.IsNaN(s) || float.IsInfinity(s)) return DefaultSensitivity;
            return Math.Max(MinSensitivity, Math.Min(MaxSensitivity, s));
        }

        /// <summary>
        /// Multiplicador de agilidade de giro angular (Pitch/Yaw/MaxAngular) em função da sensibilidade configurada:
        /// garante que subir a sensibilidade deixe a nave genuinamente mais leve e ágil (sem travar num teto lento).
        /// </summary>
        public static float TurnAgilityMultiplier(float sensitivity)
        {
            float s = ClampSensitivity(sensitivity);
            if (s <= 1.0f)
                return 0.72f + (s - MinSensitivity) / (1.0f - MinSensitivity) * 0.28f;
            return 1.0f + ((s - 1.0f) / (MaxSensitivity - 1.0f)) * 0.48f;
        }

        /// <summary>Piso minimo de dt (250 Hz) na deflexao por mouse para evitar salto a 1.0 com 1 px em FPS ultra-alto.</summary>
        public const float MinDeflectionDtSeconds = 0.004f;

        /// <summary>Deflexão [-1,1] para um delta de mouse (px no frame) e dt (s).</summary>
        public static float Deflection(float mouseDeltaPixels, float dt, float sensitivity)
        {
            if (!IsFinite(mouseDeltaPixels) || !IsFinite(dt) || dt <= 1e-5f) return 0f;
            float safeDt = Math.Max(MinDeflectionDtSeconds, dt);
            float rate = mouseDeltaPixels / safeDt;
            if (!IsFinite(rate)) return mouseDeltaPixels < 0f ? -1f : 1f;
            float n = rate * ClampSensitivity(sensitivity) / FullDeflectionPixelsPerSecond;
            if (!IsFinite(n)) return mouseDeltaPixels < 0f ? -1f : 1f;
            float a = Math.Min(1f, Math.Abs(n));
            float curved = (float)Math.Pow(a, ResponseExponent);
            if (!IsFinite(curved)) return 0f;
            return n < 0f ? -curved : curved;
        }

        /// <summary>Suavização exponencial independente do FPS.</summary>
        public static float Smooth(float current, float target, float dt)
        {
            if (!IsFinite(current)) return IsFinite(target) ? target : 0f;
            if (!IsFinite(target) || !IsFinite(dt) || dt <= 0f) return current;
            float k = 1f - (float)Math.Exp(-SmoothingRate * dt);
            if (!IsFinite(k)) return current;
            float result = current + (target - current) * k;
            return IsFinite(result) ? result : current;
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        /// <summary>
        /// Regra pura (sem Unity) do cursor livre com [SHIFT]/[ALT] em combate espacial:
        /// - Mantém o cursor destrancado enquanto o botão esquerdo iniciado em modo cursor livre ainda estiver pressionado
        ///   (impede travar o mouse no meio de um clique em botão do HUD ao soltar SHIFT 1 frame antes).
        /// - Bloqueia disparo de laser pelo mouse durante modo cursor livre e exige soltar o botão antes de voltar a atirar.
        /// </summary>
        public static void ResolveFlightCursorState(
            bool readLiveInput,
            bool shiftHeld,
            bool altHeld,
            bool textInputFocused,
            bool expandedMapOpen,
            bool uiPointerRequired,
            bool leftMouseHeld,
            bool leftMousePressedThisFrame,
            ref bool pointerClickLatchedInFreeCursor,
            ref bool suppressMouseFireUntilRelease,
            out bool wantJetFlightLock,
            out bool allowMouseWeaponFire)
        {
            // Qualquer campo de texto focado (chat global, busca do Atlas) SEMPRE libera o cursor para o jogador clicar em minimizar/enviar/abas.
            bool baseFreeCursor = !readLiveInput
                || textInputFocused
                || UniverseStarMapRules.ShouldFreeFlightCursor(shiftHeld, altHeld, expandedMapOpen, uiPointerRequired);

            if (!leftMouseHeld)
            {
                pointerClickLatchedInFreeCursor = false;
                suppressMouseFireUntilRelease = false;
            }
            else if (baseFreeCursor && leftMousePressedThisFrame)
            {
                pointerClickLatchedInFreeCursor = true;
                suppressMouseFireUntilRelease = true;
            }

            bool isFreeCursor = baseFreeCursor || pointerClickLatchedInFreeCursor;
            if (isFreeCursor && leftMouseHeld)
                suppressMouseFireUntilRelease = true;

            wantJetFlightLock = readLiveInput && !isFreeCursor;
            allowMouseWeaponFire = wantJetFlightLock && !suppressMouseFireUntilRelease;
        }
    }
}
