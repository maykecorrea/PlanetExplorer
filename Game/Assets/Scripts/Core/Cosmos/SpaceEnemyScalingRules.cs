using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem Unity) de escalonamento de vida e escudo das naves inimigas no espaco.
    /// Aplica reducao base de -25% no inicio do jogo e curva progressiva gradual por nivel,
    /// ato da historia, tier e perigo orbital.
    /// </summary>
    public static class SpaceEnemyScalingRules
    {
        /// <summary>Multiplicador base de durabilidade (-25%) para naves inimigas iniciais.</summary>
        public const float BaseEnemyShipDurabilityMultiplier = 0.75f;

        /// <summary>Multiplicador base de casco da frota hostil (1.90f * 0.75f, reducao de -25%).</summary>
        public const float HostileFleetBaseHullMultiplier = 1.425f; // 1.90f * 0.75f (-25%)

        /// <summary>
        /// Calcula o multiplicador de durabilidade (casco e escudo) de guardias orbitais e
        /// chefes de setor conforme o nivel espacial inimigo, partindo de -25% no nivel 1.
        /// </summary>
        public static float EvaluateGuardDurabilityMultiplier(int spaceEnemyLevel)
        {
            int lv = Math.Max(1, Math.Min(105, spaceEnemyLevel));
            float mult = BaseEnemyShipDurabilityMultiplier * (1f + (lv - 1) * 0.032f);
            return Math.Max(BaseEnemyShipDurabilityMultiplier, Math.Min(3.50f, mult));
        }

        /// <summary>
        /// Calcula o multiplicador adicional de progressao de HP para frotas hostis em voo livre,
        /// combinado ao casco base ja reduzido em -25% (<see cref="HostileFleetBaseHullMultiplier"/>).
        /// </summary>
        public static float EvaluateFleetProgressionHpMult(int spaceEnemyLevel)
        {
            int lv = Math.Max(1, Math.Min(105, spaceEnemyLevel));
            float mult = 1f + (lv - 1) * 0.018f;
            return Math.Max(1.0f, Math.Min(2.40f, mult));
        }

        private static readonly float[] StoryActHostileHpCurve =
        {
            1.00f, 1.05f, 1.10f, 1.16f, 1.22f,
            1.28f, 1.34f, 1.40f, 1.46f, 1.54f
        };

        /// <summary>
        /// Calcula o multiplicador progressivo de HP hostil por ato da campanha cosmica,
        /// preservando -25% no Ato I via <see cref="HostileFleetBaseHullMultiplier"/>.
        /// </summary>
        public static float EvaluateStoryActHostileHpMult(int actNumber)
        {
            if (actNumber <= 1) return StoryActHostileHpCurve[0];
            if (actNumber <= StoryActHostileHpCurve.Length) return StoryActHostileHpCurve[actNumber - 1];
            float extra = StoryActHostileHpCurve[StoryActHostileHpCurve.Length - 1] + (actNumber - StoryActHostileHpCurve.Length) * 0.08f;
            return Math.Min(2.20f, extra);
        }

        /// <summary>
        /// Calcula o multiplicador de durabilidade (HP e escudo) dos inimigos de combate orbital
        /// por tier e nivel de perigo do planeta, iniciando em -25% no tier 1 e perigo 1.
        /// </summary>
        public static float EvaluateOrbitalEnemyDurabilityMultiplier(int enemyTier, int dangerLevel)
        {
            int tier = Math.Max(1, Math.Min(6, enemyTier));
            int danger = Math.Max(1, Math.Min(10, dangerLevel));
            float mult = BaseEnemyShipDurabilityMultiplier + (tier - 1) * 0.17f + (danger - 1) * 0.06f;
            return Math.Max(BaseEnemyShipDurabilityMultiplier, Math.Min(2.40f, mult));
        }
    }
}
