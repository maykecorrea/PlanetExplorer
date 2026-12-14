namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Ajuste central de velocidade de ATAQUE BÁSICO (Mayke t679u: "Aumenta o attack speed base do personagem e dos
    /// monstros em 50%, tá muito lento o combate").
    /// Aplica-se só aos valores BASE (intervalo/cooldown do golpe básico, antecipação/impacto e tetos de playback da
    /// animação do golpe básico). Buffs, Haste/Slow, atributo de velocidade e bônus de equipamento continuam
    /// multiplicando por cima, sem mudança. Cooldowns de habilidades NÃO passam por aqui.
    /// </summary>
    public static class CombatTuning
    {
        /// <summary>+50% de velocidade de ataque básico.</summary>
        public const float BaseAttackSpeedMultiplier = 1.5f;

        /// <summary>Intervalo/antecipação/duração base ÷ 1,5.</summary>
        public static float FasterSeconds(float baseSeconds) => baseSeconds / BaseAttackSpeedMultiplier;

        /// <summary>Velocidade de reprodução (playback/rate) base × 1,5.</summary>
        public static float FasterPlayback(float basePlayback) => basePlayback * BaseAttackSpeedMultiplier;
    }
}
