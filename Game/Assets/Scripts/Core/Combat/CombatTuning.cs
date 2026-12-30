namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Ajuste central de velocidade de ATAQUE BÁSICO (Mayke t679u: "Aumenta o attack speed base do personagem e dos
    /// monstros em 50%, tá muito lento o combate").
    /// <see cref="BaseAttackSpeedMultiplier"/> (1,5x) permanece inalterado para que monstros não sejam desacelerados.
    /// <see cref="PlayerAttackSpeedMultiplier"/> (0,75x, -25%) aplica-se exclusivamente a ataques básicos do jogador e aliados.
    /// Buffs, Haste/Slow, atributo de velocidade e bônus de equipamento continuam multiplicando por cima, sem mudança.
    /// Cooldowns de habilidades NÃO passam por aqui.
    /// </summary>
    public static class CombatTuning
    {
        /// <summary>+50% de velocidade de ataque básico (compartilhado; não desacelerar monstros).</summary>
        public const float BaseAttackSpeedMultiplier = 1.5f;

        /// <summary>-25% de velocidade de ataque básico exclusiva do jogador/party.</summary>
        public const float PlayerAttackSpeedMultiplier = 0.75f;

        /// <summary>Intervalo/antecipação/duração base ÷ 1,5.</summary>
        public static float FasterSeconds(float baseSeconds) => baseSeconds / BaseAttackSpeedMultiplier;

        /// <summary>Velocidade de reprodução (playback/rate) base × 1,5.</summary>
        public static float FasterPlayback(float basePlayback) => basePlayback * BaseAttackSpeedMultiplier;

        /// <summary>Intervalo/antecipação/duração base do jogador ÷ 0,75 (-25% velocidade de ataque).</summary>
        public static float PlayerAdjustedSeconds(float baseSeconds) => baseSeconds / PlayerAttackSpeedMultiplier;

        /// <summary>Velocidade de reprodução (playback/rate) base do jogador × 0,75 (-25% velocidade de ataque).</summary>
        public static float PlayerAdjustedPlayback(float basePlayback) => basePlayback * PlayerAttackSpeedMultiplier;
    }
}
