using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Poder de Combate (CP) do herói — número único exibido na placa dourada do pedestal da ficha.
    /// Fórmula idêntica à que vivia na aba de Atributos (agora centralizada e testável em C# puro).
    /// </summary>
    public static class CombatPowerCalculator
    {
        public static int Compute(CombatUnitState unit)
        {
            if (unit == null) return 0;
            float sumRes = 0f;
            foreach (ElementalResistanceSlot slot in Enum.GetValues(typeof(ElementalResistanceSlot)))
                sumRes += unit.GetEffectiveElementalResistancePercent(slot, includeEquipmentAllBonus: true);

            return Compute(
                unit.MaxHp, unit.MaxMp, unit.EffectiveAtk, unit.EffectiveMag, unit.EffectiveDef, unit.EffectiveSpeed,
                unit.BonusCritChance * 100f, unit.PassiveMpRegenPerSecond, sumRes);
        }

        public static int Compute(int maxHp, int maxMp, int atk, int mag, int def, int spd, float critPct, float mpRegen, float sumResistancePct)
        {
            return (int)Math.Round(maxHp * 0.65f + maxMp * 0.55f + atk * 4.5f + mag * 4.5f + def * 3.2f + spd * 2.5f
                                   + critPct * 6f + mpRegen * 18f + sumResistancePct * 2f);
        }

        /// <summary>Milhar com ponto em PT ("1.819") e vírgula em EN ("1,819").</summary>
        public static string Format(int power, bool portuguese)
        {
            var culture = portuguese
                ? new System.Globalization.CultureInfo("pt-BR")
                : System.Globalization.CultureInfo.InvariantCulture;
            return Math.Max(0, power).ToString("N0", culture);
        }

        /// <summary>Valor mostrado durante a contagem animada (ease-out cúbico), t em [0,1].</summary>
        public static int CountUpValue(int from, int to, float t)
        {
            if (t <= 0f) return from;
            if (t >= 1f) return to;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            return (int)Math.Round(from + (to - from) * eased);
        }

        /// <summary>Texto do ganho que sobe da placa: "+120" (vazio se não houve ganho).</summary>
        public static string FormatGain(int before, int after, bool portuguese)
        {
            int gain = after - before;
            return gain > 0 ? "+" + Format(gain, portuguese) : string.Empty;
        }

        /// <summary>Duração (s) da contagem: curta para deltas pequenos, 1,1 s na abertura.</summary>
        public static float CountUpDuration(int from, int to)
        {
            int span = Math.Abs(to - from);
            if (span <= 0) return 0f;
            return Math.Min(1.1f, 0.35f + span * 0.0012f);
        }
    }
}
