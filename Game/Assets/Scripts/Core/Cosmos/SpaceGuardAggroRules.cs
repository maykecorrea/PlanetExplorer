using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regra pura (sem Unity) de aggro das guardiãs orbitais de um planeta.
    /// A nave do jogador dentro do raio de alerta do planeta (a partir da superfície) faz o esquadrão DAQUELE planeta
    /// engajar e voar até ela. Histerese: depois de engajada, só solta quando o jogador passa da trela, sai em dobra,
    /// ou a própria guardiã é arrastada longe demais do planeta (volta à órbita).
    /// </summary>
    public static class SpaceGuardAggroRules
    {
        /// <summary>Alerta: jogador a até superfície + 1500 m (cobre a órbita de acoplagem +350 m e a zona orbital +900 m).</summary>
        public const float AlertAltitude = 1500f;
        /// <summary>Trela: mantém a perseguição até superfície + 2100 m.</summary>
        public const float LeashAltitude = 2100f;
        /// <summary>Guardiã nunca persegue além de superfície + 2600 m do seu planeta.</summary>
        public const float GuardLeashAltitude = 2600f;

        public static bool ShouldEngage(
            bool currentlyEngaged,
            float playerAltitudeOwn,
            float guardAltitudeOwn,
            bool warpActive,
            float reacquireCooldown,
            float spawnGrace)
        {
            if (EnemyWarpAggroRules.MustDropTarget(warpActive, reacquireCooldown)) return false;
            if (currentlyEngaged)
                return playerAltitudeOwn <= LeashAltitude && guardAltitudeOwn <= GuardLeashAltitude;
            if (spawnGrace > 0f) return false;
            return playerAltitudeOwn <= AlertAltitude;
        }

        /// <summary>Velocidade de perseguição (m/s): rápida o bastante para alcançar a nave em cruzeiro sem ser instantânea.</summary>
        public static float PursuitSpeed(bool isBoss, float distanceToPlayer)
        {
            // Velocidade ~40% mais legível para dogfights táticos sem perseguição frenética
            // DS-224: ~30% mais lentas que antes (38/48) para mira confortável
            float baseSpeed = isBoss ? 27f : 34f;
            float far = Math.Max(0f, Math.Min(1f, (distanceToPlayer - 300f) / 900f));
            return baseSpeed * (1f + 0.30f * far);
        }
    }
}
