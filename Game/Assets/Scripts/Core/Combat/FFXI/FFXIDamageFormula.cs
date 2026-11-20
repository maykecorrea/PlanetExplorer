using System;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public struct PhysicalAttackParams
    {
        public int WeaponDamage;
        public int AttackerStr;
        public int DefenderVit;
        public int AttackerAttack;
        public int DefenderDefense;
        public int AttackerLevel;
        public int DefenderLevel;
        public int WscBonus;
        public float FtpMultiplier;
        public float WeaponSkillDamageBonusPercent; // WSD +%
        public bool IsCritical;
        public bool IsTwoHanded;
    }

    public struct MagicalAttackParams
    {
        public int BaseSpellDamage;
        public int AttackerIntOrMnd;
        public int DefenderIntOrMnd;
        public float IntMultiplier;
        public int MagicAttackBonus;        // MAB
        public int MagicDefenseBonus;       // MDB
        public float DayWeatherBonus;       // ex: 0.10..0.35 (Day/Weather + Obi)
        public float ElementalAffinity;     // ex: 1.0 = neutro, 1.3 = fraco, 0.5 = resistente, -1.0 = absorve!
        public bool IsMagicBurst;
        public int SkillchainStepCount;     // >= 2 para MB
        public float MagicBurstBonus1;      // Cap 0.40 (40%)
        public float MagicBurstBonus2;      // Ultrapassa o cap I
    }

    /// <summary>
    /// Fórmulas matemáticas de dano físico (fSTR, cRatio, pDIF) e mágico (MAB/MDB, Clima, Magic Burst) estilo FFXI.
    /// </summary>
    public static class FFXIDamageFormula
    {
        public const float CapMagicBurstBonus1 = 0.40f;

        /// <summary>
        /// fSTR: +1 de dano base a cada ~4 pontos de (STR - mVIT), respeitando o teto da arma.
        /// </summary>
        public static int ComputeFStr(int attackerStr, int defenderVit, int weaponDamage)
        {
            int dStr = attackerStr - defenderVit;
            int rawFStr = dStr >= 12 ? (dStr + 4) / 4 : (dStr + 6) / 4;
            int weaponRank = Math.Max(1, weaponDamage / 9);
            int maxFStr = weaponRank + 8;
            int minFStr = -weaponRank;
            return Math.Max(minFStr, Math.Min(maxFStr, rawFStr));
        }

        /// <summary>
        /// cRatio: razão Ataque / Defesa ajustada por diferença de nível, com teto de categoria de arma.
        /// </summary>
        public static float ComputeCRatio(int attack, int defense, int attackerLevel, int defenderLevel, bool isTwoHanded)
        {
            float ratio = (float)Math.Max(1, attack) / Math.Max(1, defense);
            int levelDiff = Math.Max(0, defenderLevel - attackerLevel);
            float levelPenalty = levelDiff * 0.05f;
            float cap = isTwoHanded ? 2.25f : 2.00f;
            return Math.Max(0.1f, Math.Min(cap, ratio - levelPenalty));
        }

        /// <summary>
        /// pDIF (Physical Damage Impact Factor) com variância controlada e bônus de crítico.
        /// </summary>
        public static float ComputePDif(float cRatio, bool isCritical, Random rng)
        {
            float effective = isCritical ? cRatio + 1.0f : cRatio;
            float minP = Math.Max(0.25f, effective * 0.85f);
            float maxP = Math.Min(3.25f, effective * 1.15f);
            float t = rng != null ? (float)rng.NextDouble() : 0.5f;
            return minP + (maxP - minP) * t;
        }

        public static int ComputePhysicalDamage(PhysicalAttackParams p, Random rng = null)
        {
            int fStr = ComputeFStr(p.AttackerStr, p.DefenderVit, p.WeaponDamage);
            float ftp = p.FtpMultiplier > 0f ? p.FtpMultiplier : 1f;
            int baseDamage = (int)Math.Floor((p.WeaponDamage + fStr + p.WscBonus) * ftp);
            baseDamage = Math.Max(1, baseDamage);

            float cRatio = ComputeCRatio(p.AttackerAttack, p.DefenderDefense, p.AttackerLevel, p.DefenderLevel, p.IsTwoHanded);
            float pdif = ComputePDif(cRatio, p.IsCritical, rng);
            float wsdMult = 1f + Math.Max(0f, p.WeaponSkillDamageBonusPercent) / 100f;

            return Math.Max(1, (int)Math.Floor(baseDamage * pdif * wsdMult));
        }

        /// <summary>
        /// Dano mágico completo. Retorna valor negativo se o alvo absorver o elemento (ElementalAffinity &lt; 0).
        /// </summary>
        public static int ComputeMagicalDamage(MagicalAttackParams p)
        {
            int dStat = p.AttackerIntOrMnd - p.DefenderIntOrMnd;
            float baseDmg = Math.Max(1f, p.BaseSpellDamage + dStat * Math.Max(0.5f, p.IntMultiplier));

            float mabMdbRatio = (100f + p.MagicAttackBonus) / Math.Max(10f, 100f + p.MagicDefenseBonus);
            float dayWeatherMult = 1f + Math.Max(-0.25f, Math.Min(0.45f, p.DayWeatherBonus));

            float mbMult = 1f;
            if (p.IsMagicBurst)
            {
                int extraSteps = Math.Max(0, p.SkillchainStepCount - 2);
                float baseMb = 0.35f + (extraSteps * 0.10f);
                float mbb1 = Math.Min(CapMagicBurstBonus1, Math.Max(0f, p.MagicBurstBonus1));
                float mbb2 = Math.Max(0f, p.MagicBurstBonus2);
                mbMult = 1f + baseMb + mbb1 + mbb2;
            }

            float affinity = p.ElementalAffinity == 0f ? 1f : p.ElementalAffinity;
            float total = baseDmg * mabMdbRatio * dayWeatherMult * mbMult * affinity;
            return (int)Math.Floor(total);
        }
    }
}
