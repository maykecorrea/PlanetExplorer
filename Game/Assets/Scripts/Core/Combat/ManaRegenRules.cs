using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>Estado por unidade da regeneração passiva de mana (frações acumuladas + janela de combate).</summary>
    public sealed class ManaRegenState
    {
        public float Carry;
        /// <summary>Segundos desde o último dano sofrido / gasto de MP (habilidade). Começa "fora de combate".</summary>
        public float SecondsSinceCombat = 999f;
        public int LastHp = -1;
        public int LastMp = -1;
        public float GearPctPerRound;
        public float GearRefreshTimer = 999f;
    }

    /// <summary>
    /// Regra pura (sem Unity) da regeneração passiva de MP do herói e dos companheiros ativos.
    /// Fora de combate: ~3,4% do MP máximo por segundo no nível 1 (0 → 100% em ~29 s), crescendo com Inteligência,
    /// nível e equipamento. Em combate: 35% disso (~1,2%/s). Sem sofrer dano nem gastar MP por 4 s volta à taxa cheia.
    /// </summary>
    public static class ManaRegenRules
    {
        public const float BaseOutOfCombatPctPerSecond = 0.034f;
        public const float IntelligencePctPerPoint = 0.0010f;
        public const float LevelPctPerLevel = 0.0002f;
        public const float MaxOutOfCombatPctPerSecond = 0.08f;
        public const float WisdomMpPerSecondPerPoint = 0.2f;
        public const float CombatRateFactor = 0.35f;
        public const float OutOfCombatDelaySeconds = 4f;
        public const float GearRoundSeconds = 3f;
        public const float MaxStepSeconds = 0.5f;

        /// <summary>% do MP máximo por segundo (0..1) fora de combate, sem o bônus fixo de Sabedoria.</summary>
        public static float OutOfCombatPercentPerSecond(int level, int intelligenceDelta, float gearPctPerRound)
        {
            float pct = BaseOutOfCombatPctPerSecond
                        + Math.Max(0, intelligenceDelta) * IntelligencePctPerPoint
                        + Math.Max(0, level - 1) * LevelPctPerLevel;
            pct = Math.Min(MaxOutOfCombatPctPerSecond, pct);
            if (gearPctPerRound > 0f) pct += gearPctPerRound / GearRoundSeconds;
            return pct;
        }

        /// <summary>MP por segundo fora de combate (% do MP máximo + Sabedoria fixa).</summary>
        public static float OutOfCombatPerSecond(int maxMp, int level, int intelligenceDelta, int wisdomDelta, float gearPctPerRound)
        {
            if (maxMp <= 0) return 0f;
            return maxMp * OutOfCombatPercentPerSecond(level, intelligenceDelta, gearPctPerRound)
                   + Math.Max(0, wisdomDelta) * WisdomMpPerSecondPerPoint;
        }

        public static float InCombatPerSecond(float outOfCombatPerSecond) => outOfCombatPerSecond * CombatRateFactor;

        public static bool IsInCombat(ManaRegenState s) => s != null && s.SecondsSinceCombat < OutOfCombatDelaySeconds;

        public static float EffectiveRate(ManaRegenState s, float outOfCombatPerSecond)
            => IsInCombat(s) ? InCombatPerSecond(outOfCombatPerSecond) : outOfCombatPerSecond;

        public static void NotifyCombat(ManaRegenState s) { if (s != null) s.SecondsSinceCombat = 0f; }

        /// <summary>
        /// Um passo de tempo. Detecta dano (HP caiu) e gasto de MP (MP caiu) desde o passo anterior, acumula frações e
        /// devolve o MP inteiro a somar. Morto: não regenera. dt &lt;= 0 (pausa): nada avança.
        /// </summary>
        public static int Step(ManaRegenState s, float dt, bool alive, int curHp, int curMp, int maxMp, float outOfCombatPerSecond)
        {
            if (s == null) return 0;
            if (!alive)
            {
                s.Carry = 0f; s.LastHp = curHp; s.LastMp = curMp; s.SecondsSinceCombat = 999f;
                return 0;
            }
            if (s.LastHp < 0) { s.LastHp = curHp; s.LastMp = curMp; }
            bool hit = curHp < s.LastHp || curMp < s.LastMp;
            s.LastHp = curHp; s.LastMp = curMp;
            if (hit) s.SecondsSinceCombat = 0f;
            if (dt <= 0f) return 0;
            if (dt > MaxStepSeconds) dt = MaxStepSeconds;
            if (!hit) s.SecondsSinceCombat = Math.Min(999f, s.SecondsSinceCombat + dt);
            if (maxMp <= 0 || curMp >= maxMp) { s.Carry = 0f; return 0; }
            float rate = EffectiveRate(s, outOfCombatPerSecond);
            if (rate <= 0f) return 0;
            s.Carry += rate * dt;
            int gained = (int)Math.Floor(s.Carry);
            if (gained <= 0) return 0;
            gained = Math.Min(gained, maxMp - curMp);
            s.Carry -= gained;
            s.LastMp = curMp + gained;
            return gained;
        }
    }
}
