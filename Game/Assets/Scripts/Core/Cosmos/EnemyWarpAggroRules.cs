using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Regras puras (sem Unity) de aquisição de alvo das naves inimigas frente à Dobra Quântica (t689u).
    /// Ao dobrar, toda nave inimiga PERDE o alvo e volta à patrulha; durante a dobra e por
    /// <see cref="ReacquireCooldownSeconds"/> depois dela nenhuma nave readquire o jogador,
    /// mesmo que ele apareça no destino dentro do alcance de detecção.
    /// </summary>
    public static class EnemyWarpAggroRules
    {
        /// <summary>Atraso (s) após o fim da dobra antes de readquirir o jogador.</summary>
        public const float ReacquireCooldownSeconds = 4f;

        /// <summary>Atualiza o cooldown: mantido cheio durante a dobra, decai depois dela.</summary>
        public static float TickCooldown(float cooldown, bool warpActive, float dt)
        {
            if (warpActive) return ReacquireCooldownSeconds;
            return Math.Max(0f, cooldown - Math.Max(0f, dt));
        }

        /// <summary>True se as naves devem soltar o alvo agora (dobra ativa ou cooldown correndo).</summary>
        public static bool MustDropTarget(bool warpActive, float cooldown)
        {
            return warpActive || cooldown > 0f;
        }

        /// <summary>Pode readquirir o jogador? Respeita graça de spawn, dobra, cooldown e alcance normal.</summary>
        public static bool CanAcquire(bool warpActive, float cooldown, float spawnGrace, float distToPlayer, float aggroRange)
        {
            if (MustDropTarget(warpActive, cooldown)) return false;
            if (spawnGrace > 0f) return false;
            return distToPlayer <= aggroRange;
        }
    }
}
