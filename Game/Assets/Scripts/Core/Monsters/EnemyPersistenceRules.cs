using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Regra permanente do Mayke (29/11/2026): o monstro que detecta o jogador nunca desiste.
    /// Sem leash por distância e sem timeout de aggro. Só para se o jogador morrer, teleportar,
    /// trocar de cena, ou o monstro morrer.
    /// </summary>
    public static class EnemyPersistenceRules
    {
        public const bool NeverGivesUp = true;

        /// <summary>Leash de perseguição desativado. O valor legado (22 m) fica só como raio de passeio no Idle.</summary>
        public const float LegacyWanderRadiusMeters = 22f;

        public static bool ShouldAbandonPursuit(bool heroDead, bool heroTeleportedOrLeftScene)
        {
            return heroDead || heroTeleportedOrLeftScene;
        }

        /// <summary>Nunca abandona só porque afastou da casa. Mantido como API testável da regra de leash.</summary>
        public static bool ShouldLeashByDistance(float distanceFromHomeMeters, float leashMeters)
        {
            // NeverGivesUp is a documented constant; keep the distance clause for the public API.
            return !NeverGivesUp && distanceFromHomeMeters > leashMeters;
        }
    }
}
