using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Estado visual suavizado do Campo de Força da nave no espaço 3D (puro C#, sem Unity).
    /// Elimina piscadas/strobe causadas por hits rápidos de frota, repulsor planetário em órbita
    /// e transições abruptas de SetActive(true/false).
    /// </summary>
    public struct SpaceShieldFieldVisualState
    {
        public float OverchargeEnvelope01;
        public float ImpactRippleEnvelope01;
        public float ImpactRippleTarget01;
        public float ImpactHoldRemaining;
        public float ImpactCooldownRemaining;
        public bool IsRigVisible;
        public bool AreSacredOverchargeLayersVisible;

        // Saídas calculadas para shaders & LineRenderers
        public float DomeAlpha;
        public float OverchargeDiscAlpha;
        public float MerkabaLineAlphaScale;
        public float ImpactFlash01;
        public float SpacetimeLensWeight;
        public float RigScale;
    }

    /// <summary>
    /// Regras puras anti-piscada do Campo de Força da nave espacial + limiares de impacto do repulsor.
    /// </summary>
    public static class SpaceShieldFieldVisualRules
    {
        public const float PlanetRepulsorImpactThreshold = 7.5f;
        public const float AsteroidCollisionImpactThreshold = 4.0f;
        public const float RepulsorEventCooldownSeconds = 1.25f;

        private const float ShowThreshold = 0.015f;
        private const float HideThreshold = 0.004f;
        private const float OverchargeFadeTailSeconds = 0.70f;
        private const float LightImpactDebounceSeconds = 0.35f;
        private const float HeavyImpactDebounceSeconds = 0.08f;

        /// <summary>
        /// Determina se um choque físico deve disparar evento de impacto/flash no escudo repulsor,
        /// filtrando micro-toques de gravidade orbital e spam em substeps consecutivos.
        /// </summary>
        public static bool ShouldEmitRepulsorCollisionImpact(float impactSpeed, float cooldownRemaining, bool isAsteroid)
        {
            if (cooldownRemaining > 0f) return false;
            float threshold = isAsteroid ? AsteroidCollisionImpactThreshold : PlanetRepulsorImpactThreshold;
            return impactSpeed > threshold;
        }

        /// <summary>
        /// Registra um pulso suave de impacto no campo de força com debounce anti-piscada.
        /// Ignora hits passivos quando o escudo já está zerado (evita piscar escudo inexistente).
        /// </summary>
        public static bool RegisterImpactPulse(
            ref SpaceShieldFieldVisualState state,
            float strength01,
            bool isForceFieldOvercharged,
            float currentShieldHp,
            bool heavyImpact)
        {
            if (!isForceFieldOvercharged && currentShieldHp <= 0.01f)
                return false;

            float clamped = Clamp01(strength01);
            if (clamped <= 0.01f) return false;

            // Debounce para rajadas contínuas de frota/guardas: mantém ondulação estável sem ligar/desligar o domo
            if (!heavyImpact && state.ImpactCooldownRemaining > 0f)
            {
                if (state.ImpactRippleEnvelope01 > 0.05f || state.ImpactHoldRemaining > 0f)
                {
                    state.ImpactRippleTarget01 = Math.Max(state.ImpactRippleTarget01, clamped * 0.65f);
                    state.ImpactHoldRemaining = Math.Max(state.ImpactHoldRemaining, 0.24f);
                }
                return false;
            }

            state.ImpactRippleTarget01 = Math.Max(state.ImpactRippleTarget01, clamped);
            state.ImpactHoldRemaining = Math.Max(state.ImpactHoldRemaining, heavyImpact ? 0.38f : 0.26f);
            state.ImpactCooldownRemaining = heavyImpact ? HeavyImpactDebounceSeconds : LightImpactDebounceSeconds;
            return true;
        }

        /// <summary>
        /// Avança suavemente os envelopes de Sobrecarga ([3]) e Ondulação de Impacto (sem strobe de 24 rad/s
        /// e com histerese para impedir alternância rápida de visibilidade).
        /// </summary>
        public static void Step(
            ref SpaceShieldFieldVisualState state,
            float dt,
            bool isForceFieldOvercharged,
            float forceFieldRemainingSeconds,
            float timeSeconds)
        {
            float safeDt = dt > 0f ? Math.Min(dt, 0.1f) : 0f;

            if (state.ImpactCooldownRemaining > 0f)
                state.ImpactCooldownRemaining = Math.Max(0f, state.ImpactCooldownRemaining - safeDt);

            if (state.ImpactHoldRemaining > 0f)
            {
                state.ImpactHoldRemaining = Math.Max(0f, state.ImpactHoldRemaining - safeDt);
                state.ImpactRippleEnvelope01 = MoveTowards(state.ImpactRippleEnvelope01, state.ImpactRippleTarget01, safeDt * 6.5f);
            }
            else
            {
                state.ImpactRippleTarget01 = 0f;
                state.ImpactRippleEnvelope01 = MoveTowards(state.ImpactRippleEnvelope01, 0f, safeDt * 2.2f);
            }

            // Envelope da sobrecarga [3]: entrada suave, respiração harmônica calma (94%..100%) e saída gradual sem strobe
            float overTarget = 0f;
            if (isForceFieldOvercharged)
            {
                if (forceFieldRemainingSeconds > 0f && forceFieldRemainingSeconds < OverchargeFadeTailSeconds)
                {
                    float tail = Clamp01(forceFieldRemainingSeconds / OverchargeFadeTailSeconds);
                    overTarget = SmoothStep(tail);
                }
                else
                {
                    overTarget = 1f;
                }
            }

            float overRate = overTarget >= state.OverchargeEnvelope01 ? 5.5f : 3.2f;
            state.OverchargeEnvelope01 = MoveTowards(state.OverchargeEnvelope01, overTarget, safeDt * overRate);

            float overEase = SmoothStep(state.OverchargeEnvelope01);
            float rippleEase = SmoothStep(state.ImpactRippleEnvelope01);
            float combined = Math.Max(overEase, rippleEase);

            // Histerese de ativação evita chatter em torno de 0.01
            if (!state.IsRigVisible && combined >= ShowThreshold)
                state.IsRigVisible = true;
            else if (state.IsRigVisible && combined <= HideThreshold)
                state.IsRigVisible = false;

            state.AreSacredOverchargeLayersVisible = overEase >= HideThreshold;

            // Respiração orgânica quase imperceptível (ZERO strobe de alta frequência!)
            float gentleBreath = 0.96f + 0.04f * (float)Math.Sin(timeSeconds * 3.2f);

            // Quando apenas ripple passivo (sem [3]), mantém domo sutil e translúcido (max 0.44) — nunca opaco branco!
            float overDome = overEase * 0.82f * gentleBreath;
            float passiveDome = rippleEase * 0.44f;
            state.DomeAlpha = Math.Max(overDome, passiveDome);

            // Discos Metatron/Aegis e anéis Merkaba só aparecem na Sobrecarga [3] e fazem fade sincronizado 0..1..0
            state.OverchargeDiscAlpha = overEase * 0.72f * gentleBreath;
            state.MerkabaLineAlphaScale = overEase * gentleBreath;

            // ImpactFlash limitado a 0.52 para realçar a malha cristalina sem estourar para branco leitoso
            state.ImpactFlash01 = Clamp01(rippleEase * 0.52f);

            // Lente espaço-tempo sutil atrás do domo (nunca estoura sobre a nave)
            state.SpacetimeLensWeight = Clamp01(Math.Max(overEase * 0.48f, rippleEase * 0.24f));

            // Escala estável (mínima expansão elegante na ativação)
            state.RigScale = 0.94f + 0.06f * Math.Max(overEase, rippleEase);
        }

        private static float Clamp01(float v) => v <= 0f ? 0f : (v >= 1f ? 1f : v);
        private static float SmoothStep(float t)
        {
            float c = Clamp01(t);
            return c * c * (3f - 2f * c);
        }

        private static float MoveTowards(float cur, float tgt, float maxDelta)
        {
            if (Math.Abs(tgt - cur) <= maxDelta) return tgt;
            return cur + Math.Sign(tgt - cur) * maxDelta;
        }
    }
}
