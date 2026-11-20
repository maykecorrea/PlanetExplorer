using System;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public struct HasteProfile
    {
        /// <summary>Equipment Haste (0..1). Cap oficial: 25% (256/1024).</summary>
        public float EquipmentHaste;

        /// <summary>Magic Haste (0..1). Cap oficial: 43.75% (448/1024).</summary>
        public float MagicHaste;

        /// <summary>Job Ability Haste (0..1). Cap oficial: 25% (256/1024).</summary>
        public float JobAbilityHaste;

        /// <summary>Dual Wield % (0..1). Reduz delay mas também reduz TP ganho por golpe (mesmo acima do cap global!).</summary>
        public float DualWield;

        /// <summary>Redução fixa de Delay de Martial Arts (Monk).</summary>
        public int MartialArtsDelayReduction;

        /// <summary>Store TP (ex: 35 = +35% TP ganho por golpe).</summary>
        public float StoreTpBonus;
    }

    public struct DelayAndTpResult
    {
        public float EffectiveEquipmentHaste;
        public float EffectiveMagicHaste;
        public float EffectiveJobAbilityHaste;
        public float TotalHaste;
        public float RawReductionProduct;
        public float ClampedDelayMultiplier;
        public float FinalDelaySeconds;
        public int BaseTpPerHit;
        public int FinalTpPerHit;
        public bool IsDualWieldOvercapped;
    }

    /// <summary>
    /// Calculadora fiel de Delay, Haste (4 categorias + teto global 80%) e ganho de TP (0-3000) estilo FFXI.
    /// </summary>
    public static class DelayAndHasteCalculator
    {
        public const float CapEquipmentHaste = 256f / 1024f;     // 25.00%
        public const float CapMagicHaste = 448f / 1024f;         // 43.75%
        public const float CapJobAbilityHaste = 256f / 1024f;    // 25.00%
        public const float MinDelayMultiplier = 0.20f;           // 80.00% de redução máxima global
        public const int MaxTp = 3000;
        public const int MinWsTp = 1000;

        /// <summary>
        /// Calcula o Delay final em segundos (base FFXI: 60 delay = 1 segundo) e o TP ganho por golpe.
        /// </summary>
        public static DelayAndTpResult Compute(int combinedWeaponDelay, HasteProfile profile, bool isDualWielding)
        {
            int effectiveBaseDelay = Math.Max(60, combinedWeaponDelay - Math.Max(0, profile.MartialArtsDelayReduction));

            float eqHaste = Clamp(profile.EquipmentHaste, 0f, CapEquipmentHaste);
            float magHaste = Clamp(profile.MagicHaste, 0f, CapMagicHaste);
            float jaHaste = Clamp(profile.JobAbilityHaste, 0f, CapJobAbilityHaste);

            float totalHaste = Clamp(eqHaste + magHaste + jaHaste, 0f, 0.80f);
            float dw = isDualWielding ? Clamp(profile.DualWield, 0f, 0.80f) : 0f;

            // Equação oficial: Delay Final = (1 - DualWield%) * (1 - HasteTotal%), travado em >= 0.20
            float rawProduct = (1f - dw) * (1f - totalHaste);
            bool dwOvercapped = isDualWielding && dw > 0f && rawProduct < MinDelayMultiplier;
            float clampedMult = Math.Max(MinDelayMultiplier, rawProduct);

            float finalDelayUnits = effectiveBaseDelay * clampedMult;
            float finalDelaySeconds = finalDelayUnits / 60f;

            // Cálculo de TP por golpe:
            // Haste NÃO penaliza TP; Dual Wield continua reduzindo o delay usado para TP MESMO se passar do cap global de 80%!
            float tpBasisDelay = isDualWielding
                ? Math.Max(60f, (effectiveBaseDelay * (1f - dw)) * 0.5f)
                : effectiveBaseDelay;

            int baseTp = ComputeBaseTpFromDelay(tpBasisDelay);
            int finalTp = (int)Math.Floor(baseTp * (1f + Math.Max(0f, profile.StoreTpBonus) / 100f));

            return new DelayAndTpResult
            {
                EffectiveEquipmentHaste = eqHaste,
                EffectiveMagicHaste = magHaste,
                EffectiveJobAbilityHaste = jaHaste,
                TotalHaste = totalHaste,
                RawReductionProduct = rawProduct,
                ClampedDelayMultiplier = clampedMult,
                FinalDelaySeconds = finalDelaySeconds,
                BaseTpPerHit = baseTp,
                FinalTpPerHit = Math.Max(1, finalTp),
                IsDualWieldOvercapped = dwOvercapped
            };
        }

        /// <summary>
        /// Curva moderna de TP base por golpe em FFXI (escala 0..3000) baseada no Delay da arma.
        /// </summary>
        public static int ComputeBaseTpFromDelay(float delay)
        {
            if (delay <= 180f)
                return (int)Math.Floor(61f + ((delay - 180f) * 63f) / 360f);
            if (delay <= 450f)
                return (int)Math.Floor(61f + ((delay - 180f) * 88f) / 270f);
            if (delay <= 480f)
                return (int)Math.Floor(149f + ((delay - 450f) * 20f) / 30f);
            if (delay <= 530f)
                return (int)Math.Floor(169f + ((delay - 480f) * 20f) / 50f);
            return (int)Math.Floor(189f + ((delay - 530f) * 35f) / 470f);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
